namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// As conferências de publicação que antes olhavam só as fases, estendidas às etapas, e as
/// recusas do tipo de ato declarado contra a classificação dele no catálogo (UNI-REQ-0157).
/// </summary>
public sealed class ConferenciasDoCronogramaNasEtapasTests
{
    private static readonly string HashFixo = new('a', 64);

    private static ProcessoSeletivo ProcessoConforme(FaseCronograma? fase = null) =>
        ProcessoConformeFactory.Criar(fase: fase, declararConvencao: false);

    private static ReferenciaRegra Algoritmo() => ReferenciaRegra.De(
        ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo(), "v1", new string('b', 64));

    private static ContextoDeContagemDePrazos ComCalendario() => new(
        CalendarioDiasUteisCongelado.Criar(
            Guid.CreateVersion7(),
            "2026",
            CoberturaDeTeste.Para2026,
            [DiaNaoUtilCongelado.Criar(new DateOnly(2026, 1, 1), "NACIONAL", null, null, null).Value!]).Value,
        FusoInstitucional: TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId));

    private static Result<VersaoConfiguracao> Publicar(
        ProcessoSeletivo processo,
        ContextoDeContagemDePrazos contexto,
        TiposDeAtoUnicosPorObjeto? tipos = null) => processo.Publicar(
            new CenarioDeCongelamento { Dados = ProcessoConformeFactory.Dados(), Documento = new DocumentoCongelado("{}"u8.ToArray(), "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "teste", Contagem = contexto, TiposDeAtoUnicos = tipos ?? TiposDeAtoUnicosDeTeste.Nenhum });

    private static IEnumerable<string> Vermelhos(ProcessoSeletivo processo, ContextoDeContagemDePrazos contexto, TiposDeAtoUnicosPorObjeto? tipos = null) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(contexto, tiposDeAtoUnicos: tipos, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo))
            .Where(static i => !i.Ok).Select(static i => i.Codigo);

    private static RecursoDaEtapa Janela(Guid produtoAncoraId) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('d', 64)),
        ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = ApoioConformidadePublicabilidadeEstrutural.FormularioDoRecurso },
        produtoAncoraId).Value!;

    /// <summary>
    /// Dá à única etapa do processo o par preliminar e definitivo do mesmo tipo e uma janela de
    /// recurso em dias úteis ancorada no preliminar. A etapa é mutada direto, como o EF a
    /// hidrataria: o que se prova aqui são as conferências do agregado, não a gravação.
    /// </summary>
    private static EtapaProcesso ComRecursoNaEtapa(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.DefinirProdutos(
        [
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();
        Guid preliminar = etapa.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        etapa.DefinirRecursos([Janela(preliminar)]).IsSuccess.Should().BeTrue();
        etapa.DefinirBancas([BancasDeTeste.DeRecursosDaEtapa()]);
        ApoioConformidadePublicabilidadeEstrutural.DeclararFormularioDoRecurso(processo, processo.CronogramaFases.Single(f => f.Codigo == etapa.FaseCodigo));
        return etapa;
    }

    [Fact(DisplayName = "Recurso só na etapa, em dias úteis: sem convenção de contagem a publicação é recusada e o item fica vermelho")]
    public void RecursoSoNaEtapa_SemAlgoritmo_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ComRecursoNaEtapa(processo);

        Vermelhos(processo, ComCalendario()).Should().Contain("algoritmo_contagem_prazo_nao_declarado");

        Result<VersaoConfiguracao> publicar = Publicar(processo, ComCalendario());

        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("ProcessoSeletivo.AlgoritmoContagemPrazoNaoDeclarado");
    }

    [Fact(DisplayName = "Recurso só na etapa, em dias úteis: sem calendário vigente a publicação é recusada e o item fica vermelho")]
    public void RecursoSoNaEtapa_SemCalendario_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ComRecursoNaEtapa(processo);
        processo.DefinirAlgoritmoContagemPrazo(Algoritmo()).IsSuccess.Should().BeTrue();

        Vermelhos(processo, ContextoDeContagemDePrazos.SemCalendario).Should().Contain("calendario_vigente_ausente");

        Result<VersaoConfiguracao> publicar = Publicar(processo, ContextoDeContagemDePrazos.SemCalendario);

        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("ProcessoSeletivo.CalendarioVigenteAusente");
    }

    [Fact(DisplayName = "Etapa com a janela ancorada fora dos preliminares dela, como o documento a entrega: item vermelho e a conferência de publicação recusa")]
    public void AncoraDaEtapaForaDosPreliminares_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        EtapaProcesso etapa = ComRecursoNaEtapa(processo);
        processo.DefinirAlgoritmoContagemPrazo(Algoritmo()).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).SemEtapas().ComEtapa(AncoradaNoResultadoDefinitivo(etapa)).Montar();
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Com(ComCalendario(), motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo);

        ChecklistDeConformidade.AvaliarConformidade(lida, cadastros).Where(static i => !i.Ok).Select(static i => i.Codigo)
            .Should().Equal("cronograma_ancora_do_recurso_da_etapa");

        Result<VersaoConfiguracao> publicar = processo.Publicar(
            new CenarioDeCongelamento { Dados = ProcessoConformeFactory.Dados(), Documento = new DocumentoCongelado("{}"u8.ToArray(), "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "teste" }, lida, cadastros);

        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("EtapaProcesso.AncoraNaoEhProdutoPreliminarDaEtapa");
    }

    // O documento lido entrega a etapa sem a conferência da gravação, que recusa a âncora que não é produto preliminar.
    private static EtapaProcesso AncoradaNoResultadoDefinitivo(EtapaProcesso etapa) => new ModeloDeEtapa(etapa.Nome)
    {
        Ordem = etapa.Ordem,
        FaseCodigo = etapa.FaseCodigo,
        Produtos = [.. etapa.Produtos],
        Recursos = [Janela(etapa.Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Id)],
        Bancas = [.. etapa.Bancas],
    }.Adotada();

    [Fact(DisplayName = "Etapa que publica o preliminar sem o definitivo do mesmo tipo: a gravação das etapas aceita, e o fechamento do ciclo é conferido na publicação")]
    public void EtapaComPreliminarSemDefinitivo_GravacaoAceita()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.DefinirProdutos(
        [
            ProdutoDaEtapa.Criar("GABARITO", PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();

        Result gravar = processo.DefinirEtapas([etapa], new([]));

        gravar.IsSuccess.Should().BeTrue(gravar.Error?.Message);
    }

    [Fact(DisplayName = "Etapa que publica o preliminar sem o definitivo do mesmo tipo, carregada do banco: item vermelho e a publicação recusa")]
    public void EtapaComPreliminarSemDefinitivo_PublicacaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        processo.Etapas.Single().DefinirProdutos(
        [
            ProdutoDaEtapa.Criar("GABARITO", PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();

        Vermelhos(processo, ContagemDePrazosDeTeste.ComCalendarioVigente).Should().Equal("cronograma_conclusao_do_ciclo_recursal");

        Result<VersaoConfiguracao> publicar = Publicar(processo, ContagemDePrazosDeTeste.ComCalendarioVigente);

        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("ProcessoSeletivo.EtapaComPreliminarSemDefinitivo");
    }

    private static TiposDeAtoUnicosPorObjeto Catalogo(string codigo, bool ehResultado, bool congela) =>
        TiposDeAtoUnicosPorObjeto.ParaChecklist(
            new Dictionary<string, string>(StringComparer.Ordinal),
            [],
            new Dictionary<string, ClassificacaoDoTipoDeAto>(StringComparer.Ordinal)
            {
                ["RESULTADO_CLASSIFICACAO"] = new(true, false),
                [codigo] = new(ehResultado, congela),
            },
            new Dictionary<string, string>(StringComparer.Ordinal) { ["RESULTADO_CLASSIFICACAO"] = "Resultado", [codigo] = "Tipo de ato de teste" });

    private static FaseCronograma FaseComProdutos(params ProdutoDaFase[] produtos)
    {
        PublicacoesDaFase publicacoes = HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa();
        return FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, agrupaEtapas: true, permitePedidoDeReenvio: false,
            coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
            UnidadeResponsavel: UnidadesDeTeste.Ceps),
        publicacoes with { Produtos = [publicacoes.Produtos[0], .. produtos] },
        bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase()]).Value!;
    }

    [Fact(DisplayName = "Tipo classificado como resultado declarado sem papel: item vermelho e a publicação recusa")]
    public void ResultadoSemPapel_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme(FaseComProdutos(
            ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo),
            ProdutoDaFase.Criar("GABARITO", papel: null)));
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        TiposDeAtoUnicosPorObjeto tipos = Catalogo("GABARITO", ehResultado: true, congela: false);

        Vermelhos(processo, ContagemDePrazosDeTeste.ComCalendarioVigente, tipos).Should().Equal("cronograma_resultado_declarado_com_papel");

        Result<VersaoConfiguracao> publicar = Publicar(processo, ContagemDePrazosDeTeste.ComCalendarioVigente, tipos);

        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("ProcessoSeletivo.ResultadoDeclaradoSemPapel");
    }

    [Fact(DisplayName = "Tipo que congela a configuração declarado como item de resultado: item vermelho e a publicação recusa")]
    public void TipoQueCongelaComoResultado_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme(FaseComProdutos(ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)));
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        TiposDeAtoUnicosPorObjeto tipos = Catalogo("RESULTADO_CLASSIFICACAO", ehResultado: true, congela: true);

        Vermelhos(processo, ContagemDePrazosDeTeste.ComCalendarioVigente, tipos).Should().Equal("cronograma_tipo_que_congela_nao_eh_resultado");

        Result<VersaoConfiguracao> publicar = Publicar(processo, ContagemDePrazosDeTeste.ComCalendarioVigente, tipos);

        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("ProcessoSeletivo.TipoQueCongelaDeclaradoComoResultado");
    }

    [Fact(DisplayName = "Tipo que não é resultado, sem papel, com classificação vigente é aceito")]
    public void TipoQueNaoEhResultadoSemPapel_Passa()
    {
        ProcessoSeletivo processo = ProcessoConforme(FaseComProdutos(
            ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo),
            ProdutoDaFase.Criar("COMUNICADO", papel: null)));
        ContagemDePrazosDeTeste.DeclararConvencao(processo);

        Vermelhos(processo, ContagemDePrazosDeTeste.ComCalendarioVigente, Catalogo("COMUNICADO", ehResultado: false, congela: false))
            .Should().BeEmpty();
        Vermelhos(processo, ContagemDePrazosDeTeste.ComCalendarioVigente).Should().BeEmpty();
    }
}
