namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A fase de habilitação em chamadas, com recurso contra as três análises: a documental é julgada pela banca de recursos da fase; a
/// heteroidentificação e a avaliação biopsicossocial têm, cada uma, várias bancas de recursos na própria etapa, que impedem quem
/// avaliou a pessoa de julgar.
/// </summary>
internal sealed class HabilitacaoComRecursoDeTeste
{
    private const string CodigoDaFase = "HABILITACAO";

    internal static string ChaveDaFase => "fase_da_habilitacao";

    internal Guid Documental { get; private set; }

    internal Guid Heteroidentificacao { get; private set; }

    internal Guid Biopsicossocial { get; private set; }

    internal Guid BancaDeRecursosDaFase { get; private set; }

    internal Guid Fase { get; private set; }

    /// <summary>Uma configuração nova, com a banca de recursos da fase como o teste pedir.</summary>
    /// <param name="idDaBanca">O identificador da banca de recursos da fase; nulo gera um.</param>
    /// <param name="regra">A regra de deliberação dela; nula é a de três integrantes com votação.</param>
    internal ConfiguracaoPublicada Publicar(
        bool impede = false, string modalidadeAtendida = "LB_PPI", Guid? idDaBanca = null, RegraDeDeliberacao? regra = null)
    {
        BancaRequerida daFase = BancaRequerida.ReconstruirDosDadosSalvos(Chave("recursos_da_fase"), idDaBanca ?? Guid.CreateVersion7(),
            TiposDeBancaCopiadosDeTeste.DeRecursos(), [], regra ?? BancasDeTeste.Regra());
        daFase.DeclararImpedimentoDeQuemAvaliou(impede);
        EtapaProcesso[] etapas =
        [
            Analise(1, "documental", TipoDeBanca.AnaliseDocumental, bancasDeRecursos: 0),
            Analise(2, "heteroidentificacao", TipoDeBanca.Heteroidentificacao, bancasDeRecursos: 3),
            Analise(3, "biopsicossocial", TipoDeBanca.AvaliacaoBiopsicossocial, bancasDeRecursos: 4),
        ];
        (Documental, Heteroidentificacao, Biopsicossocial, BancaDeRecursosDaFase) = (etapas[0].Id, etapas[1].Id, etapas[2].Id, daFase.Id);

        return Configuracao(daFase, etapas, modalidadeAtendida);
    }

    /// <summary>
    /// Uma configuração em que a análise documental é da própria fase, por uma banca que só atende uma categoria de candidato e, sem
    /// banca de recursos, julga o recurso.
    /// </summary>
    internal ConfiguracaoPublicada PublicarComAvaliadoraDeUmaCategoria()
    {
        BancaRequerida daFase = BancaRequerida.Criar(
            Chave("documental_da_renda"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental),
            [CategoriaJulgada.Criar(Guid.CreateVersion7(), "RENDA", "Renda")], BancasDeTeste.Regra());

        return Configuracao(daFase, [], "LB_PPI");
    }

    internal ConfiguracaoPublicada PublicarSemBancaDeRecurso(params BancaDaEtapa[] bancas)
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, bancas);
        Documental = etapa.Id;
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO_HABILITACAO", PapelDaPublicacaoPrevista.Preliminar);
        FaseCronograma fase = FaseCronograma.Criar(Chave(ChaveDaFase),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), CodigoDaFase, OrigemDataFase.NaExecucao, agrupaEtapas: true,
                permitePedidoDeReenvio: true, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(true),
            new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Cga),
            new PublicacoesDaFase([preliminar], Recurso(preliminar.Id)), []).ValorEsperado();
        Fase = fase.TipoFaseOrigemId;
        return BancasDaChamadaDeTeste.Configuracao(fase, [etapa],
            bancas.ToDictionary(static banca => banca.Chave.Valor, static _ => (string[]?)["LB_PPI"]));
    }

    /// <summary>Uma configuração em que a etapa informada analisa as pessoas, e o recurso da fase alcança a decisão dela.</summary>
    internal ConfiguracaoPublicada PublicarCom(EtapaProcesso analise, IReadOnlyDictionary<string, string[]?>? modalidades = null)
    {
        BancaRequerida daFase = BancaRequerida.Criar(
            Chave("recursos_da_fase"), TiposDeBancaCopiadosDeTeste.DeRecursos(), [], BancasDeTeste.Regra());

        if (modalidades is null) { return Configuracao(daFase, [analise], "LB_PPI"); }
        FaseCronograma fase = CriarFase(daFase);
        Fase = fase.TipoFaseOrigemId;
        return BancasDaChamadaDeTeste.Configuracao(fase, [analise], modalidades);
    }

    private ConfiguracaoPublicada Configuracao(BancaRequerida daFase, EtapaProcesso[] etapas, string modalidadeAtendida)
    {
        FaseCronograma fase = CriarFase(daFase);
        Fase = fase.TipoFaseOrigemId;
        return BancasDaChamadaDeTeste.Configuracao(
            fase, etapas, new Dictionary<string, string[]?> { [daFase.Chave.Valor] = [modalidadeAtendida] });
    }

    private static EtapaProcesso Analise(int ordem, string nome, TipoDeBanca tipo, int bancasDeRecursos)
    {
        List<BancaDaEtapa> bancas = [BancasDaChamadaDeTeste.Banca($"avaliadora_{nome}", tipo)];
        for (int numero = 1; numero <= bancasDeRecursos; numero++)
        {
            BancaDaEtapa recursos = BancasDaChamadaDeTeste.Banca(
                $"recursos_{nome}_{numero}", TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia);
            recursos.DeclararImpedimentoDeQuemAvaliou(true);
            bancas.Add(recursos);
        }

        return BancasDaChamadaDeTeste.Etapa(ordem, null, [.. bancas]);
    }

    private static FaseCronograma CriarFase(BancaRequerida banca)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO_HABILITACAO", PapelDaPublicacaoPrevista.Preliminar);

        return FaseCronograma.Criar(
            Chave(ChaveDaFase),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), CodigoDaFase, OrigemDataFase.NaExecucao, agrupaEtapas: true,
                permitePedidoDeReenvio: true, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(true),
            new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Cga),
            new PublicacoesDaFase([preliminar], Recurso(preliminar.Id)), [banca]).ValorEsperado();
    }

    private static RegraRecursoFase Recurso(Guid produtoContestado)
    {
        ReferenciaRegra prazo = ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64));
        ProcedimentosDeRecurso procedimentos = ProcedimentosDeRecurso.De(
        [
            Procedimento(TipoMotivoDeDecisao.AnaliseDocumental),
            Procedimento(TipoMotivoDeDecisao.Heteroidentificacao),
            Procedimento(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial),
        ]);

        return RegraRecursoFase.Criar(
            prazo, ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis), produtoContestado, procedimentos).ValorEsperado();
    }

    private static ProcedimentoDeRecursoDeclarado Procedimento(TipoMotivoDeDecisao tipo) => ProcedimentoDeRecursoDeclarado.De(
        tipo, alvo: null, ReferenciaRegra.De(RegraDeProcedimentoDoRecurso.Conferencia.Codigo(), "v1", new string('7', 64)));

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).ValorEsperado();
}
