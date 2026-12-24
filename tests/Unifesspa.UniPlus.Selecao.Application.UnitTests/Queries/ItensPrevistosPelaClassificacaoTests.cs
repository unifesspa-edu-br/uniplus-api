namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>
/// O que a lista dos itens previstos entrega a quem consulta a classificação na unidade da fase: só os itens que a decidem, da fase
/// e das etapas dela, somados ao que as outras permissões da pessoa já mostram.
/// </summary>
public sealed class ItensPrevistosPelaClassificacaoTests
{
    private static readonly Guid Ceps = UnidadesDeTeste.Ceps.OrigemId;
    private static readonly Guid Cga = UnidadesDeTeste.Cga.OrigemId;

    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _resultadoDoCeps = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaFase _avisoDoCeps = ProdutoDaFase.Criar(OutraMateria, null);
    private readonly ProdutoDaFase _resultadoDaCga = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaFase _avisoDaCga = ProdutoDaFase.Criar(OutraMateria, null);
    private readonly ProdutoDaFase _resultadoDaHabilitacao = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaEtapa _resultadoDaProva = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaEtapa _avisoDaProva = ProdutoDaEtapa.Criar(OutraMateria, null);
    private readonly ProdutoDaEtapa _resultadoDaAnalise = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaEtapa _resultadoSemFase = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);

    public ItensPrevistosPelaClassificacaoTests()
    {
        Publicar(UnidadesDeTeste.Ceps, UnidadesDeTeste.Cga);
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "Quem só consulta a classificação recebe o item da fase e o da etapa dela que a decidem, e nada mais")]
    public async Task SoClassificacao_SoOsItensQueADecidem()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);

        ProdutosPrevistosDoProcessoDto lista = await ListaAsync();

        FaseComProdutosPrevistosDto fase = lista.Fases.Should().ContainSingle().Subject;
        fase.Codigo.Should().Be("RESULTADO");
        fase.Produtos.Select(static p => p.Id).Should().Equal(_resultadoDaCga.Id);
        EtapaComProdutosPrevistosDto etapa = fase.Etapas.Should().ContainSingle().Subject;
        etapa.Nome.Should().Be("Prova");
        etapa.Produtos.Select(static p => p.Id).Should().Equal(_resultadoDaProva.Id);
        lista.EtapasSemFase.Should().BeEmpty("a etapa sem fase não tem unidade, ainda que decida a classificação");
        Itens(lista).Should().OnlyContain(static p => p.DecideClassificacao);
    }

    [Fact(DisplayName = "O item que decide a classificação vem igual ao que a unidade dona vê, com o ato, e a fase diz que a pessoa não pode publicar")]
    public async Task SoClassificacao_ItemIgualAoDaDona()
    {
        AtoDoProcesso ato = _cenario.Publicar(Materia, _resultadoDaCga.Id);
        _cenario.Acesso.QueAcompanhaOProcesso();
        ProdutoPrevistoDto vistoPelaDona = Itens(await ListaAsync()).Single(p => p.Id == _resultadoDaCga.Id);
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QueConsultaAClassificacaoNaUnidade(Cga);

        FaseComProdutosPrevistosDto fase = (await ListaAsync()).Fases.Single();

        fase.Produtos.Single().Ato!.Id.Should().Be(ato.Id);
        Json(fase.Produtos.Single()).Should().Be(Json(vistoPelaDona));
        fase.TemPermissaoParaPublicar.Should().BeFalse();
        fase.Etapas.Single().Produtos.Single().PodePublicar.Should().BeTrue("diz se o item pode sair agora, e não se a pessoa pode publicá-lo");
    }

    [Fact(DisplayName = "Quem publica numa fase e consulta a classificação em outra recebe a primeira inteira e, da outra, só o que decide a classificação")]
    public async Task PublicaEmUmaEConsultaEmOutra_Soma()
    {
        _cenario.Acesso.QuePublicaNaUnidade(Ceps).QueConsultaAClassificacaoNaUnidade(Cga);

        ProdutosPrevistosDoProcessoDto lista = await ListaAsync();

        lista.Fases.Select(static f => (f.Codigo, f.TemPermissaoParaPublicar)).Should().Equal(("INSCRICAO", true), ("RESULTADO", false));
        Itens(lista).Select(static p => p.Id).Should().BeEquivalentTo(
            [_resultadoDoCeps.Id, _avisoDoCeps.Id, _resultadoDaCga.Id, _resultadoDaProva.Id]);
    }

    [Theory(DisplayName = "Consultar a classificação não muda o que recebe quem já publica na mesma fase ou acompanha o processo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task JaAlcancaTudo_ClassificacaoNaoMudaNada(bool acompanha)
    {
        _ = acompanha ? _cenario.Acesso.QueAcompanhaOProcesso() : _cenario.Acesso.QuePublicaNaUnidade(Cga);
        ProdutosPrevistosDoProcessoDto antes = await ListaAsync();
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);

        ProdutosPrevistosDoProcessoDto depois = await ListaAsync();

        Json(depois).Should().Be(Json(antes));
        Itens(depois).Select(static p => p.Id).Should().Contain([_avisoDaCga.Id, _avisoDaProva.Id, _resultadoDaAnalise.Id, _resultadoDaHabilitacao.Id]);
    }

    [Fact(DisplayName = "A fase sem item próprio que decida a classificação aparece quando uma etapa dela a decide")]
    public async Task SoAEtapaDecide_FaseAparece()
    {
        _cenario.Cronograma(
            [FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "RESULTADO", 1, _avisoDaCga)], [Decidindo(Etapa("Prova", "RESULTADO", _resultadoDaProva))]);
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);

        FaseComProdutosPrevistosDto fase = (await ListaAsync()).Fases.Should().ContainSingle().Subject;

        fase.Produtos.Should().BeEmpty();
        fase.Etapas.Single().Produtos.Select(static p => p.Id).Should().Equal(_resultadoDaProva.Id);
    }

    [Fact(DisplayName = "Quando nenhum item das fases alcançadas decide a classificação, a lista vem vazia, e não a recusa")]
    public async Task NenhumItemDecide_ListaVazia()
    {
        _cenario.Cronograma(
            [FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 1, _resultadoDaHabilitacao)],
            [Etapa("Análise documental", "HABILITACAO", _resultadoDaAnalise)]);
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);

        ProdutosPrevistosDoProcessoDto lista = await ListaAsync();

        lista.Fases.Should().BeEmpty();
        lista.EtapasSemFase.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem consulta a classificação só em outra unidade recebe a recusa do processo inexistente, antes de qualquer leitura")]
    public async Task OutraUnidade_RecusaAntesDeLer()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(_cenario.Acesso.UnidadeDona);

        Result<ProdutosPrevistosDoProcessoDto> resultado = await _cenario.Consultar();

        resultado.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _cenario.Processos.ReceivedCalls().Should().BeEmpty();
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
        _cenario.Documentos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quando a retificação publicada troca as unidades das fases, a pessoa passa a ver os itens da fase que a unidade dela conduz")]
    public async Task RetificacaoPublicada_ValeAUnidadeNova()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);
        Publicar(UnidadesDeTeste.Cga, UnidadesDeTeste.Ceps);

        ProdutosPrevistosDoProcessoDto lista = await ListaAsync();

        lista.Fases.Should().ContainSingle().Which.Codigo.Should().Be("INSCRICAO");
        Itens(lista).Select(static p => p.Id).Should().Equal(_resultadoDoCeps.Id);
    }

    private void Publicar(UnidadeResponsavelSnapshot daInscricao, UnidadeResponsavelSnapshot doResultado) => _cenario.Cronograma(
        [
            Decidindo(FaseDaUnidade(daInscricao, Guid.CreateVersion7(), "INSCRICAO", 1, _resultadoDoCeps, _avisoDoCeps)),
            Decidindo(FaseDaUnidade(doResultado, Guid.CreateVersion7(), "RESULTADO", 2, _resultadoDaCga, _avisoDaCga)),
            FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 3, _resultadoDaHabilitacao),
        ],
        [
            Decidindo(Etapa("Prova", "RESULTADO", _resultadoDaProva, _avisoDaProva)),
            Etapa("Análise documental", "RESULTADO", _resultadoDaAnalise),
            Decidindo(Etapa("Entrevista", null, _resultadoSemFase)),
        ]);

    private static FaseCronograma Decidindo(FaseCronograma fase) => FaseComTiposDeDecisaoBuilder.Reconstituir(fase, ["CLASSIFICACAO"]);

    private static EtapaProcesso Decidindo(EtapaProcesso etapa)
    {
        etapa.DefinirTiposDeDecisao(["CLASSIFICACAO"]).IsSuccess.Should().BeTrue();
        return etapa;
    }

    private async Task<ProdutosPrevistosDoProcessoDto> ListaAsync()
    {
        Result<ProdutosPrevistosDoProcessoDto> resultado = await _cenario.Consultar();
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    private static IEnumerable<ProdutoPrevistoDto> Itens(ProdutosPrevistosDoProcessoDto lista) =>
        lista.Fases.SelectMany(static f => f.Produtos.Concat(f.Etapas.SelectMany(static e => e.Produtos)))
            .Concat(lista.EtapasSemFase.SelectMany(static e => e.Produtos));

    private static string Json<T>(T valor) => JsonSerializer.Serialize(valor, JsonSerializerOptions.Web);
}
