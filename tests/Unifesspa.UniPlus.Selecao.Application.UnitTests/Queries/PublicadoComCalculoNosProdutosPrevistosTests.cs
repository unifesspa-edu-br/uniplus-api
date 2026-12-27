namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>A lista dos itens previstos diz se a publicação do ciclo vigente de cada item tem cálculo ligado.</summary>
public sealed class PublicadoComCalculoNosProdutosPrevistosTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _preliminar;
    private readonly ProdutoDaFase _definitivo;
    private readonly ProdutoDaFase _daOutraUnidade = ProdutoDaFase.Criar(OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaFase _semPapel = ProdutoDaFase.Criar(OutraMateria, null);

    public PublicadoComCalculoNosProdutosPrevistosTests()
    {
        (_preliminar, _definitivo) = Par();
        _cenario.Cronograma(
        [
            QueClassifica(FaseDaUnidade(UnidadesDeTeste.Ceps, Guid.CreateVersion7(), "CLASSIFICACAO", 1, _preliminar, _definitivo, _semPapel)),
            QueClassifica(FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 2, _daOutraUnidade)),
        ]);
    }

    [Fact(DisplayName = "O item que decide a classificação e ainda não foi publicado no ciclo vem sem a indicação de cálculo")]
    public async Task ItemNaoPublicado_Nulo() =>
        (await _cenario.ItemDaFase(_preliminar.Id)).PublicadoComCalculo.Should().BeNull();

    [Fact(DisplayName = "O item cuja publicação tem cálculo ligado vem como publicado com cálculo")]
    public async Task PublicadoComCalculo_Verdadeiro()
    {
        _cenario.ComCalculoLigado(_cenario.Publicar(Materia, _preliminar.Id).Id);

        (await _cenario.ItemDaFase(_preliminar.Id)).PublicadoComCalculo.Should().BeTrue();
    }

    [Fact(DisplayName = "O item publicado sem cálculo ligado vem como publicado sem cálculo, e não como item sem a indicação")]
    public async Task PublicadoSemCalculo_Falso()
    {
        _cenario.Publicar(Materia, _preliminar.Id);

        (await _cenario.ItemDaFase(_preliminar.Id)).PublicadoComCalculo.Should().BeFalse();
    }

    [Fact(DisplayName = "O item publicado que não decide a classificação vem sem a indicação, e nenhuma ligação é lida")]
    public async Task ItemQueNaoDecide_NuloSemLeitura()
    {
        _cenario.ComCalculoLigado(_cenario.Publicar(OutraMateria, _semPapel.Id).Id);

        (await _cenario.ItemDaFase(_semPapel.Id)).PublicadoComCalculo.Should().BeNull();
        _cenario.PublicacoesDoCalculo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem item publicado, a consulta não lê ligação alguma")]
    public async Task SemPublicacao_SemLeitura()
    {
        (await _cenario.Consultar()).IsSuccess.Should().BeTrue();

        _cenario.PublicacoesDoCalculo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Com vários itens publicados, uma só leitura pergunta pelo ato vigente de cada um, que no corrigido é a correção")]
    public async Task VariosItens_UmaLeituraComOsAtosVigentes()
    {
        AtoDoProcesso original = _cenario.Publicar(Materia, _preliminar.Id);
        AtoDoProcesso correcao = _cenario.Publicar(Materia, _preliminar.Id, corrige: original.Id);
        AtoDoProcesso definitivo = _cenario.Publicar(Materia, _definitivo.Id);

        (await _cenario.Consultar()).IsSuccess.Should().BeTrue();

        await LeuUmaVezAsync(correcao.Id, definitivo.Id);
    }

    [Theory(DisplayName = "No item corrigido vale a ligação da correção, e não a do ato corrigido")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ItemCorrigido_ValeALigacaoDaCorrecao(bool ligadoACorrecao)
    {
        AtoDoProcesso original = _cenario.Publicar(Materia, _preliminar.Id);
        AtoDoProcesso correcao = _cenario.Publicar(Materia, _preliminar.Id, corrige: original.Id);
        _cenario.ComCalculoLigado(ligadoACorrecao ? correcao.Id : original.Id);

        (await _cenario.ItemDaFase(_preliminar.Id)).PublicadoComCalculo.Should().Be(ligadoACorrecao);
    }

    [Fact(DisplayName = "A retificação abre novo ciclo sem indicação de cálculo, mesmo com cálculo no ciclo anterior")]
    public async Task CicloNovoSemPublicacao_IndicacaoDeCalculoNula()
    {
        AtoDoProcesso primeira = _cenario.Publicar(Materia, _preliminar.Id);

        ProdutoPrevistoDto item = await ProjetarCiclo(declarado: true, [primeira.Id]);

        item.Ciclo.Should().Be(2);
        item.PublicadoComCalculo.Should().BeNull();
    }

    [Theory(DisplayName = "A indicação de cálculo da nova publicação considera somente o ato do ciclo 2")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CicloNovoPublicado_IndicacaoDeCalculoDoAtoAtual(bool calculoNoNovoAto)
    {
        AtoDoProcesso primeira = _cenario.Publicar(Materia, _preliminar.Id);
        (await ProjetarCiclo(declarado: true, [primeira.Id])).Ciclo.Should().Be(2);
        IdentidadeDoItemDoEdital identidade = _cenario.ItensDoCronograma[_preliminar.Id];
        AtoDoProcesso segunda = _cenario.Publicar(Materia, _preliminar.Id,
            publicacao: PublicacaoDoItemDoEdital.Original(identidade, 2, primeira.Id));

        ProdutoPrevistoDto item = await ProjetarCiclo(declarado: false, [calculoNoNovoAto ? segunda.Id : primeira.Id]);

        item.Ciclo.Should().Be(2);
        item.PublicadoComCalculo.Should().Be(calculoNoNovoAto);
    }

    private async Task<ProdutoPrevistoDto> ProjetarCiclo(bool declarado, HashSet<Guid> atosComCalculo)
    {
        IdentidadeDoItemDoEdital item = _cenario.ItensDoCronograma[_preliminar.Id];
        ConfiguracaoVigente vigente = await _cenario.VigenteAsync();
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De(_cenario.AtosDoProcesso), declarado ? [new(item, 1)] : []);
        return ProjecaoDosProdutosPrevistos.Projetar(
            new(NomeDoProcesso, vigente, ciclos, new HashSet<string>([Materia]), static _ => null!,
                new RecursosContraOsPreliminares(new Dictionary<Guid, PrazoDeRecurso>(), new HashSet<Guid>(), new Dictionary<Guid, int>(), Agora), atosComCalculo, static _ => null),
            new(AlcancaOProcessoInteiro: true, [], []))
            .Fases.SelectMany(f => f.Produtos).Single(p => p.Id == _preliminar.Id);
    }

    [Fact(DisplayName = "A ligação do ato de fase que a pessoa não alcança não é lida")]
    public async Task AtoForaDoAlcance_NaoELido()
    {
        AtoDoProcesso doCeps = _cenario.Publicar(Materia, _preliminar.Id);
        _cenario.Publicar(OutraMateria, _daOutraUnidade.Id);
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Ceps.OrigemId);

        (await _cenario.Consultar()).IsSuccess.Should().BeTrue();

        await LeuUmaVezAsync(doCeps.Id);
    }

    private async Task LeuUmaVezAsync(params Guid[] atos)
    {
        _cenario.PublicacoesDoCalculo.ReceivedCalls().Should().ContainSingle();
        await _cenario.PublicacoesDoCalculo.Received(1).ListarAtosComCalculoAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Order().SequenceEqual(atos.Order())), Arg.Any<CancellationToken>());
    }

    private static FaseCronograma QueClassifica(FaseCronograma fase) =>
        FaseComTiposDeDecisaoBuilder.Reconstituir(fase, ["CLASSIFICACAO"]);
}
