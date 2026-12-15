namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

public sealed class ConferenciaDasCondicoesDaExigenciaRecusasTests
{
    [Fact]
    public async Task Definir_ClausulaNegativa_RecusaNoCampoDaCondicao()
    {
        Result resultado = await DefinirAsync("INSCRICAO", new CondicaoGatilhoInput(-1, "SEXO", "IGUAL", "\"FEMININO\""));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("CondicaoGatilho.ClausulaInvalida");
        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].clausula");
    }

    [Fact]
    public async Task Definir_ClausulaNegativaComDadoDeFasePosterior_RecusaAmbos()
    {
        Result resultado = await DefinirAsync("HOMOLOGACAO_INSCRICOES", new CondicaoGatilhoInput(-1, "COR_RACA", "IGUAL", "\"PRETA\""));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].clausula", "CondicaoGatilho.ClausulaInvalida"),
            ("regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].dado", "ProcessoSeletivo.DadoConhecidoEmFasePosterior"));
    }

    [Fact]
    public async Task Definir_ClausulaNegativaEOperadorIncompativel_RecusaAmbosEmOrdem()
    {
        Result resultado = await DefinirAsync("INSCRICAO", new(0, "SEXO", "MAIOR_IGUAL", "1"), new(-1, "COR_RACA", "IGUAL", "\"PRETA\""));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[1].clausula",
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].operador");
        resultado.Error!.Code.Should().Be("CondicaoGatilho.ClausulaInvalida");
    }

    [Fact]
    public async Task Definir_DuasCondicoesComOperadorIncompativel_RecusaCadaPosicao()
    {
        Result resultado = await DefinirAsync("INSCRICAO", new(2, "SEXO", "MAIOR_IGUAL", "1"), new(0, "COR_RACA", "MAIOR_IGUAL", "1"));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].operador",
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[1].operador");
    }

    [Fact]
    public async Task Definir_OperadorIncompativelEDadoDeFasePosterior_RecusaAmbos()
    {
        Result resultado = await DefinirAsync("HOMOLOGACAO_INSCRICOES", new(0, "SEXO", "MAIOR_IGUAL", "1"), new(1, "COR_RACA", "IGUAL", "\"PRETA\""));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].operador",
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[1].dado");
    }

    [Fact]
    public async Task Definir_DuasCondicoesDeFasePosterior_RecusaCadaPosicao()
    {
        Result resultado = await DefinirAsync("HOMOLOGACAO_INSCRICOES", new(0, "COR_RACA", "IGUAL", "\"PRETA\""), new(1, "COR_RACA", "IGUAL", "\"PARDA\""));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].dado",
            "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[1].dado");
    }

    private static async Task<Result> DefinirAsync(string faseDaCor, params CondicaoGatilhoInput[] condicoes)
    {
        FaseCronograma inscricao = Fase(1, "INSCRICAO");
        (ProcessoSeletivo processo, Mocks mocks, Guid tipo) = ProcessoComAmplaConcorrencia(inscricao, Fase(2, "HOMOLOGACAO_INSCRICOES"));
        DeclararOFormularioDaExigencia(processo, inscricao.Id);
        ColetarDado(processo, "SEXO", TipoDeCampo.EscolhaUnica);
        ColetarDado(processo, "COR_RACA", TipoDeCampo.EscolhaUnica);
        IReadOnlyList<DadoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Com([]).Select(dado =>
            dado.Codigo == "COR_RACA" ? dado with { PontoResolucao = faseDaCor } : dado with { PontoResolucao = "INSCRICAO" })];
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(catalogo);
        ItemDocumentoExigidoDeTeste item = GeralNoFormularioDaExigencia(inscricao.Id, tipo).Condicional(condicoes);
        return await HandleAsync(mocks, new(processo.Id, [RegraDeComprovacaoDeTeste.DeDocumento(item).Construir()]));
    }

    private static FaseCronograma Fase(int ordem, string codigo) => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(new Guid(ordem, 0, 0, new byte[8]), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: codigo == "INSCRICAO", coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
}
