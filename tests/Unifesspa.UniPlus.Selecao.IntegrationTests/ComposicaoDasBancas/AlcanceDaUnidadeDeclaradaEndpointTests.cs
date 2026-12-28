namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas.PedidosDaComposicao;

/// <summary>
/// Até onde vai a unidade que a etapa declara: alcança as bancas de recurso da etapa, não passa às unidades acima e abaixo dela na
/// estrutura e não dispensa o impedimento de quem se inscreveu no processo.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AlcanceDaUnidadeDeclaradaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A unidade acima e a unidade abaixo da declarada recebem não encontrada; a declarada consulta e inclui")]
    public async Task Acao_UnidadesAcimaEAbaixo_NaoAlcancam()
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        Unidade acima = await CadastrarAsync(processo.Contexto, null);
        Unidade declarada = await CadastrarAsync(processo.Contexto, acima.Id);
        Unidade abaixo = await CadastrarAsync(processo.Contexto, declarada.Id);
        await processo.DeclararUnidadeDasBancasAsync(new(declarada.Id, "DECLARADA", "DECLARADA", "Unidade fictícia"));

        InclusaoDeTeste inclusao = new(processo.Heteroidentificacao, await processo.NovaPessoaNaPortariaAsync());

        (await ConsultarEIncluirAsync(processo.ProcessoId, inclusao, acima.Id)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
        (await ConsultarEIncluirAsync(processo.ProcessoId, inclusao, abaixo.Id)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
        (await ConsultarEIncluirAsync(processo.ProcessoId, inclusao, declarada.Id)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.Created);
    }

    [Fact(DisplayName = "A banca de recurso da etapa segue a unidade que a etapa declara")]
    public async Task Acao_BancaDeRecursoDaEtapa_NaDeclarada()
    {
        await using UniPlusDbContext contexto = ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString);
        (Guid processoId, VinculosDaBanca deRecurso) = await PublicarComBancaDeRecursoAsync(contexto);
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(contexto, processoId, "1", deRecurso.BancaId);
        InclusaoDeTeste inclusao = new(deRecurso, (await PortariasNoBancoDeTeste.IncluirAsync(contexto, portaria.Id, new("emissor", "a"))).Id);
        InclusaoDeTeste outraInclusao = new(deRecurso, (await PortariasNoBancoDeTeste.IncluirAsync(contexto, portaria.Id, new("emissor", "b"))).Id);
        (await ConsultarEIncluirAsync(processoId, inclusao, UnidadesDeTeste.Ceps.OrigemId)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.Created);

        await ProcessoComUnidadeDasBancas.DeclararUnidadeDasBancasAsync(contexto, processoId, UnidadesDeTeste.Cga);

        (await ConsultarEIncluirAsync(processoId, outraInclusao, UnidadesDeTeste.Ceps.OrigemId)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
        (await ConsultarEIncluirAsync(processoId, outraInclusao, UnidadesDeTeste.Cga.OrigemId)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.Created);
    }

    [Fact(DisplayName = "A pessoa inscrita no processo continua impedida de integrar a banca, também na unidade declarada")]
    public async Task Incluir_PessoaInscritaNoProcesso_Recusa()
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(processo.ProcessoId, DateTimeOffset.UtcNow);
        processo.Contexto.Inscricoes.Add(inscricao);
        await processo.Contexto.SaveChangesAsync();
        string conta = await NovaContaNaUnidadeAsync(fixture.Factory.Services, UnidadesDeTeste.Cga.OrigemId);
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid pessoa = await processo.NovaPessoaNaPortariaAsync(new(inscricao.EmissorToken, inscricao.ContaId));

        using HttpResponseMessage resposta = await EnviarAsync(cliente, processo.ProcessoId, InclusaoNa(processo.Heteroidentificacao, pessoa), conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("uniplus.selecao.banca.impedida_por_inscricao_no_processo");
        (await processo.DesignacoesAsync(processo.Heteroidentificacao)).Should().HaveCount(3);
    }

    private sealed record InclusaoDeTeste(VinculosDaBanca Banca, Guid PessoaDaPortariaId);

    private async Task<HttpStatusCode[]> ConsultarEIncluirAsync(Guid processoId, InclusaoDeTeste inclusao, Guid unidade)
    {
        string conta = await NovaContaNaUnidadeAsync(fixture.Factory.Services, unidade);
        using HttpClient cliente = fixture.Factory.CreateClient();

        return
        [
            await SituacaoDaRespostaAsync(cliente, processoId, ConsultaDa(inclusao.Banca), conta),
            await SituacaoDaRespostaAsync(cliente, processoId, InclusaoNa(inclusao.Banca, inclusao.PessoaDaPortariaId), conta),
        ];
    }

    private static async Task<Unidade> CadastrarAsync(UniPlusDbContext contexto, Guid? superior)
    {
        string sigla = $"U{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        Unidade unidade = Unidade.Criar(
            $"Unidade fictícia {sigla}",
            new IdentificadoresDaUnidade(sigla.ToLowerInvariant(), sigla, sigla, null),
            new CidadeDaUnidade("1504208", "Marabá", "PA"),
            new VigenciaDaUnidade(new DateOnly(2020, 1, 1), null),
            superior, TipoUnidade.Centro, true).Value!;
        contexto.Unidades.Add(unidade);
        await contexto.SaveChangesAsync();

        return unidade;
    }

    private async Task<(Guid ProcessoId, VinculosDaBanca DeRecurso)> PublicarComBancaDeRecursoAsync(UniPlusDbContext contexto)
    {
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("Banca de recurso da etapa");
        EtapaProcesso etapa = processo.Etapas.Single();
        ChaveLocal chaveDaBancaDeRecurso = ChaveLocal.Criar("banca_de_recurso_da_etapa").Value!;
        etapa.DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista), BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDeRecursos, chaveDaBancaDeRecurso)]);
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
        await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(() => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), processo);
        EtapaProcesso publicada = await contexto.Set<EtapaProcesso>().AsNoTracking().Include(e => e.Bancas).SingleAsync(e => e.Id == etapa.Id);
        BancaDaEtapa banca = publicada.Bancas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos);

        return (processo.Id, VinculosDaBanca.From(processo.CronogramaFases.Single().Id, banca.Id, etapa.Id).Value!);
    }
}
