namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenarioDoRecursoDaEtapa;

/// <summary>
/// O recurso da etapa declara o resultado preliminar de cuja divulgação o prazo corre, e nada mais sobre o início do prazo. Todos
/// os recursos são conferidos, na ordem de posição, e a recusa da regra ou da publicação de referência não esconde a dos parâmetros.
/// </summary>
public sealed class DeclaracaoDosRecursosDaEtapaTests
{
    private const string AtoQueCongela = "EDITAL_DE_ABERTURA";
    private const string RegraForaDoCatalogo = "REGRA_QUE_O_CATALOGO_NAO_TEM";
    private const string AtoForaDaEtapa = "ATO_QUE_A_ETAPA_NAO_PUBLICA";
    private const string OutraRegraDePrazo = "OUTRA_REGRA_DE_PRAZO";

    [Fact(DisplayName = "O recurso da etapa sem o evento que inicia o prazo, com o resultado preliminar indicado, é aceito")]
    public async Task Handle_RecursoComResultadoPreliminar_Aceita()
    {
        CenarioDoRecursoDaEtapa cenario = new();

        await cenario.DefinirComSucessoAsync(Etapa(comRecurso: false) with { Recursos = [RecursoContra(TipoDoAto)] });

        RecursoDaEtapa recurso = cenario.Processo.Etapas.Single().Recursos.Single();
        recurso.ProdutoAncoraId.Should().Be(cenario.Processo.Etapas.Single().Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id);
    }

    [Theory(DisplayName = "O recurso sem o resultado preliminar indicado é recusado como campo obrigatório, no caminho do campo")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_SemAtoDeReferencia_RecusaNoCampo(string? atoDeReferencia)
    {
        CenarioDoRecursoDaEtapa cenario = new();

        Result resultado = await cenario.DefinirAsync(Etapa(comRecurso: false) with { Recursos = [RecursoContra(atoDeReferencia)] });

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].recursos[0].atoAncoraCodigo", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Dois recursos sobre o mesmo resultado preliminar são recusados no segundo, com a mensagem que pede um recurso para cada resultado")]
    public async Task Handle_DoisRecursosNoMesmoPreliminar_Recusa()
    {
        CenarioDoRecursoDaEtapa cenario = new();

        Result resultado = await cenario.DefinirAsync(
            Etapa(comRecurso: false) with { Recursos = [RecursoContra(TipoDoAto), RecursoContra(TipoDoAto)] });

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("etapas[0].recursos[1].atoAncoraCodigo", "EtapaProcesso.RecursoDuplicadoNaEtapa",
                "Cada resultado preliminar da etapa abre um prazo só: declare um único recurso para cada um."));
    }

    // Quatro recursos, cada um com uma recusa que não depende das outras: se uma escondesse a seguinte, quem configura
    // corrigiria um recurso por vez, reenviando o pedido a cada correção.
    [Fact(DisplayName = "As recusas de todos os recursos saem juntas e na ordem: nenhuma recusa de um recurso esconde a de outro")]
    public async Task DeclararAsync_RecusasDeVariosRecursos_SaemTodasNaOrdem()
    {
        CenarioDoRecursoDaEtapa cenario = await CenarioComDoisPreliminaresAsync();

        Result resultado = await cenario.DeclararRecursosAsync(
            Etapa(comRecurso: false) with { Recursos = RecursosComRecusasIndependentes() },
            CatalogoQueCongela(true),
            CatalogoDeRegrasSemARegra(RegraForaDoCatalogo));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(RecusasDosQuatroRecursos);
    }

    private static readonly (string? Campo, string Codigo)[] RecusasDosQuatroRecursos =
    [
        ("recursos[0].atoAncoraCodigo", "RecursoDaEtapa.AncoraEmAtoCongelante"),
        ("recursos[1].regraCodigo", "RecursoDaEtapa.RegraCatalogoInvalida"),
        ("recursos[1].prazoValor", "RecursoDaEtapa.PrazoNaoPositivo"),
        ("recursos[1].efeitoSuspensivo", "RecursoDaEtapa.EfeitoSuspensivoNaoDeclarado"),
        ("recursos[1].quemPodeRecorrer", "RecursoDaEtapa.QuemPodeRecorrerNaoDeclarado"),
        ("recursos[2].atoAncoraCodigo", "EtapaProcesso.AncoraNaoEhProdutoPreliminarDaEtapa"),
        ("recursos[3].atoAncoraCodigo", "EtapaProcesso.RecursoDuplicadoNaEtapa"),
    ];

    // A regra consta do catálogo como regra de prazo de recurso, mas não conta o prazo a partir de uma publicação: a recusa sai no
    // campo da regra e não esconde a do procedimento declarado no mesmo recurso.
    [Fact(DisplayName = "A regra de prazo que não conta da publicação é recusada no campo da regra, junto da recusa do procedimento")]
    public async Task DeclararAsync_RegraDePrazoDeOutroTipoEProcedimentoRecusado_SaemJuntas()
    {
        CenarioDoRecursoDaEtapa cenario = new();
        await cenario.DefinirComSucessoAsync(Etapa(comRecurso: false));
        RecursoDaEtapaInput recurso = RecursoContra(TipoDoAto) with
        {
            RegraCodigo = OutraRegraDePrazo,
            Procedimentos = [new ProcedimentoDeRecursoInput("OUTRO_TIPO", "PROCEDIMENTO_RECURSO_RECALCULO", "v1", null)],
        };

        Result resultado = await cenario.DeclararRecursosAsync(
            Etapa(comRecurso: false) with { Recursos = [recurso] }, CatalogoComOAto(), CatalogoDeRegrasDePrazoComOCodigoPedido());

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("recursos[0].regraCodigo", "RecursoDaEtapa.RegraCatalogoInvalida"),
            ("recursos[0].procedimentos[0].tipoDeDecisao", "MotivoDeDecisao.TipoInvalido"));
    }

    [Fact(DisplayName = "A regra de prazo que não conta da publicação e o resultado que congela a configuração são recusados juntos")]
    public async Task DeclararAsync_RegraDePrazoDeOutroTipoEAtoQueCongela_SaemJuntas()
    {
        CenarioDoRecursoDaEtapa cenario = await CenarioComDoisPreliminaresAsync();

        Result resultado = await cenario.DeclararRecursosAsync(
            Etapa(comRecurso: false) with { Recursos = [RecursoContra(AtoQueCongela) with { RegraCodigo = OutraRegraDePrazo }] },
            CatalogoQueCongela(true),
            CatalogoDeRegrasDePrazoComOCodigoPedido());

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("recursos[0].regraCodigo", "RecursoDaEtapa.RegraCatalogoInvalida"),
            ("recursos[0].atoAncoraCodigo", "RecursoDaEtapa.AncoraEmAtoCongelante"));
    }

    private static async Task<CenarioDoRecursoDaEtapa> CenarioComDoisPreliminaresAsync()
    {
        CenarioDoRecursoDaEtapa cenario = new();
        await cenario.DefinirComSucessoAsync(
            Etapa(comRecurso: false, produtos: [new(AtoQueCongela, "PRELIMINAR"), new(TipoDoAto, "PRELIMINAR")]), CatalogoQueCongela(false));
        return cenario;
    }

    private static RecursoDaEtapaInput[] RecursosComRecusasIndependentes() =>
        [RecursoContra(AtoQueCongela), ComRegraForaEParametrosRecusados(), RecursoContra(AtoForaDaEtapa), RecursoContra(TipoDoAto)];

    private static RecursoDaEtapaInput ComRegraForaEParametrosRecusados() => RecursoContra(TipoDoAto) with
    {
        RegraCodigo = RegraForaDoCatalogo,
        PrazoValor = 0m,
        EfeitoSuspensivo = null,
        QuemPodeRecorrer = null,
    };

    private static ITipoAtoPublicadoReader CatalogoQueCongela(bool congela)
    {
        ITipoAtoPublicadoReader catalogo = Substitute.For<ITipoAtoPublicadoReader>();
        catalogo.ObterVigenteAsync(Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new TipoAtoPublicadoView(
                chamada.ArgAt<string>(0), $"Ato {chamada.ArgAt<string>(0)}",
                CongelaConfiguracao: congela && chamada.ArgAt<string>(0) == AtoQueCongela, UnicoPorObjeto: false,
                EfeitoIrreversivel: false, EhResultado: true));
        return catalogo;
    }

    private static IRegraCatalogoReader CatalogoDeRegrasSemARegra(string codigoAusente)
    {
        IRegraCatalogoReader regras = Substitute.For<IRegraCatalogoReader>();
        regras.ObterAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.ArgAt<string>(0) == codigoAusente ? null : RegraCatalogo.Criar(
                "RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO", "v1", TipoRegra.RegraPrazoRecurso,
                JsonDocument.Parse("{}").RootElement, JsonDocument.Parse("[]").RootElement, "Lei 9.784/1999, art. 59"));
        return regras;
    }

    // Qualquer código pedido consta do catálogo com o próprio código: o de procedimento como regra de procedimento, e os demais como
    // regra de prazo de recurso.
    private static IRegraCatalogoReader CatalogoDeRegrasDePrazoComOCodigoPedido()
    {
        IRegraCatalogoReader regras = Substitute.For<IRegraCatalogoReader>();
        regras.ObterAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(chamada => RegraCatalogo.Criar(
                chamada.ArgAt<string>(0), "v1", TipoDaRegraPedida(chamada.ArgAt<string>(0)),
                JsonDocument.Parse("{}").RootElement, JsonDocument.Parse("[]").RootElement, "Lei 9.784/1999, art. 59"));
        return regras;
    }

    private static TipoRegra TipoDaRegraPedida(string codigo) =>
        codigo.StartsWith("PROCEDIMENTO_RECURSO_", StringComparison.Ordinal) ? TipoRegra.RegraProcedimentoRecurso : TipoRegra.RegraPrazoRecurso;
}
