namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// A leitura do catálogo de dados: o leitor cross-módulo ordenado por código, a resolução por chave
/// natural e a hipótese legal e a finalidade que a Seleção congela.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class DadoCandidatoLeituraTests
{
    private readonly ConfiguracaoDbFixture _fixture;

    public DadoCandidatoLeituraTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A Seleção lê do catálogo a hipótese legal e a finalidade de cada dado, para congelá-las junto da classificação")]
    public async Task Leitor_TrazAHipoteseLegalEAFinalidadeDoDado()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        IReadOnlyList<DadoCandidatoView> dados = await new DadoCandidatoReader(ctx).ListarAsync(CancellationToken.None);

        DadoCandidatoView modalidade = dados.Single(f => f.Codigo == "MODALIDADE");
        modalidade.ClassificacaoProtecaoValor.Should().Be(ClassificacaoDeProtecao.Interno);
        modalidade.HipoteseLegalValor.Should().Be(HipoteseLegalTratamento.CumprimentoObrigacaoLegal);
        modalidade.FinalidadeTratamento.Should().Be(DadoCandidatoSeed.Itens.Single(i => i.Codigo == "MODALIDADE").FinalidadeTratamento);
    }

    [Fact(DisplayName = "Reader (resolvível de fora do assembly) lista ordenado por código e projeta a view com PontoResolucao/Binding")]
    public async Task Reader_Lista_OrdenadoPorCodigo()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        // Os dados de sistema entre os listados: o catálogo também tem dados do administrador semeados.
        IReadOnlyList<DadoCandidatoView> views =
            [.. (await new DadoCandidatoReader(ctx).ListarAsync()).Where(static v => DadoCandidatoSeed.Itens.Any(i => i.Codigo == v.Codigo))];

        views.Should().HaveCount(DadoCandidatoSeed.Itens.Count);
        DadoCandidatoSementeDosEixosTests.ConferirDadosDaValidade(await ctx.DadosCandidato.AsNoTracking().ToListAsync());
        ConferirDadosDaValidade(views);
        views.Select(v => v.Codigo).Should().BeInAscendingOrder(StringComparer.Ordinal);
        ConferirCorRaca(views.Single(v => v.Codigo == "COR_RACA"));
        ConferirFaixaEtaria(views.Single(v => v.Codigo == "FAIXA_ETARIA"));
        views.Single(v => v.Codigo == "MODALIDADE").ValoresDominioDeclarados.Should().BeNull("MODALIDADE é escopo-processo, sem DadoValorDominio filhos");
    }

    [Fact(DisplayName = "Reader resolve por chave natural e devolve null para código inexistente")]
    public async Task Reader_ObterPorCodigo_ResolveOuNull()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        var reader = new DadoCandidatoReader(ctx);

        DadoCandidatoView? sexo = await reader.ObterPorCodigoAsync("SEXO");
        sexo.Should().NotBeNull();
        sexo!.ValoresDominioDeclarados.Should().NotBeNull()
            .And.HaveCount(3)
            .And.ContainSingle(v => v.Codigo == "MASCULINO");

        DadoCandidatoView? inexistente = await reader.ObterPorCodigoAsync("NAO_EXISTE");
        inexistente.Should().BeNull();
    }

    [Fact(DisplayName = "A leitura do catálogo para a consulta pública devolve a mesma view do leitor da Seleção, com os operadores do dado")]
    public async Task LeitorDoCatalogo_DevolveAViewEOsOperadoresDoDado()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        var reader = new DadoCandidatoReader(ctx);

        IReadOnlyList<DadoDoCatalogoDto> doCatalogo = await ((IDadoCandidatoDoCatalogoReader)reader).ListarAsync();

        IReadOnlyList<DadoCandidatoView> views = await reader.ListarAsync();
        doCatalogo.Select(static f => f.Dado).Should().BeEquivalentTo(views, options => options.WithStrictOrdering());
        DadoDoCatalogoDto corRaca = doCatalogo.Single(static f => f.Dado.Codigo == "COR_RACA");
        corRaca.OperadoresAdmitidos.Select(static o => o.Codigo).Should().Equal("IGUAL", "DIFERENTE", "ALGUM_DE", "NENHUM_DE");
    }

    [Fact(DisplayName = "A leitura do catálogo para a consulta pública resolve por código e devolve null para código inexistente")]
    public async Task LeitorDoCatalogo_ObterPorCodigo_ResolveOuNull()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        IDadoCandidatoDoCatalogoReader reader = new DadoCandidatoReader(ctx);

        DadoDoCatalogoDto? sexo = await reader.ObterPorCodigoAsync("SEXO");

        sexo.Should().NotBeNull();
        sexo!.Dado.Codigo.Should().Be("SEXO");
        sexo.OperadoresAdmitidos.Should().NotBeEmpty();
        (await reader.ObterPorCodigoAsync("NAO_EXISTE")).Should().BeNull();
    }

    private static void ConferirDadosDaValidade(IReadOnlyList<DadoCandidatoView> views)
    {
        DadoCandidatoView pergunta = views.Single(static v => v.Codigo == "CIN_TEM_DATA_DE_VALIDADE");
        (pergunta.DominioValor, pergunta.OrigemValor).Should().Be((TipoDoDado.SimOuNao, OrigemDado.Declarado));
        DadoCandidatoView idade = views.Single(static v => v.Codigo == "IDADE_NA_DATA_DO_ENVIO");
        (idade.DominioValor, idade.OrigemValor).Should().Be((TipoDoDado.Numerico, OrigemDado.Calculado));
    }

    private static void ConferirCorRaca(DadoCandidatoView corRaca)
    {
        corRaca.DominioValor.Should().Be(TipoDoDado.Opcao);
        corRaca.OrigemValor.Should().Be(OrigemDado.Declarado);
        corRaca.CardinalidadeValor.Should().Be(QuantidadeDeValores.ValorUnico);
        corRaca.PontoResolucao.Should().Be("INSCRICAO");
        corRaca.Binding.Should().Be("CAMPO_FORMULARIO:COR_RACA");
        // A view projeta os códigos dos valores declarados em ValoresDominio, que o consumidor
        // cross-módulo (PredicadoDnfValidador) usa como domínio do categórico estático.
        corRaca.ValoresDominio.Should().Equal("BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA", "NAO_INFORMADO");
        corRaca.ValoresDominioDeclarados.Should().NotBeNull().And.HaveCount(6);
        corRaca.ValoresDominioDeclarados!.Select(v => v.Codigo).Should().Contain("PRETA");
    }

    private static void ConferirFaixaEtaria(DadoCandidatoView faixaEtaria)
    {
        faixaEtaria.Nome.Should().Be("Idade", "o comprovante mostra a idade em anos, com o rótulo do catálogo");
        faixaEtaria.OrigemValor.Should().Be(OrigemDado.Calculado);
        faixaEtaria.Binding.Should().Be("ATRIBUTO_CANDIDATO:FAIXA_ETARIA");
        faixaEtaria.ValoresDominioDeclarados.Should().BeNull();
    }
}
