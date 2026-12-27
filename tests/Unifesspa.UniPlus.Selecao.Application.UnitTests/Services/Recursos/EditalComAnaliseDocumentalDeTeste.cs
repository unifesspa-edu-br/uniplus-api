namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um edital publicado com uma fase de habilitação: recurso contra a análise documental e as bancas que a avaliam.</summary>
internal sealed class EditalComAnaliseDocumentalDeTeste
{
    internal EditalComAnaliseDocumentalDeTeste(int bancasDaAnalise = 1, bool comHeteroidentificacao = false)
    {
        Versao = RecursoContraAClassificacaoDoPsr.Edital(
            ProcessoId, File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "historicos-prd", "psr-publicado-em-producao.envelope.json")));
        BancaRequerida[] bancas =
        [
            .. Enumerable.Range(0, bancasDaAnalise).Select(static posicao => Banca(posicao)),
            .. comHeteroidentificacao ? [Banca(bancasDaAnalise, TipoDeBanca.Heteroidentificacao)] : Array.Empty<BancaRequerida>(),
        ];
        FaseCronograma fase = Fase(bancas, outraDecisao: comHeteroidentificacao ? TipoMotivoDeDecisao.Heteroidentificacao : null);
        Envelope = ComAFase(new EnvelopeCodec().Reidratar(Versao).Value!, fase);
        Bancas = [.. bancas.Select(static banca => banca.Id)];
        Lugar = LugarDaDecisao.DaFase(fase.TipoFaseOrigemId);
        Recurso = new(Lugar, "Habilitação", fase.RegraRecurso!.Parametros, fase.RegraRecurso.Procedimentos);
    }

    internal Guid ProcessoId { get; } = Guid.CreateVersion7();

    internal VersaoConfiguracao Versao { get; }

    internal EnvelopeReidratado Envelope { get; }

    internal IReadOnlyList<Guid> Bancas { get; }

    internal LugarDaDecisao Lugar { get; }

    internal RecursoContraOResultado Recurso { get; }

    internal static BancaRequerida Banca(int posicao, TipoDeBanca tipo = TipoDeBanca.AnaliseDocumental) => BancaRequerida.Criar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar($"banca-{posicao}").Value,
        TiposDeBancaCopiadosDeTeste.De(tipo), []);

    /// <param name="bancas">As bancas da análise documental.</param>
    /// <param name="formularioDoRecurso">O formulário que o recurso indica; nulo quando o teste não o preenche.</param>
    internal static FaseCronograma Fase(
        IReadOnlyList<BancaRequerida> bancas, string? formularioDoRecurso = null, TipoMotivoDeDecisao? outraDecisao = null)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO_HABILITACAO", PapelDaPublicacaoPrevista.Preliminar);

        return Fase(preliminar, bancas, RegraDeRecurso(preliminar.Id, formularioDoRecurso, outraDecisao));
    }

    private static FaseCronograma Fase(ProdutoDaFase preliminar, IReadOnlyList<BancaRequerida> bancas, RegraRecursoFase recurso) => FaseCronograma.Reidratar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("habilitacao").Value!,
        Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "HABILITACAO", origemData: OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(Ordem: 1, Inicio: null, Fim: null, UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([preliminar], recurso),
        bancas);

    private static RegraRecursoFase RegraDeRecurso(
        Guid produtoPreliminarId, string? formularioDoRecurso, TipoMotivoDeDecisao? outraDecisao) => RegraRecursoFase.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = formularioDoRecurso },
        produtoPreliminarId,
        ProcedimentosDeRecurso.De(
            [
                Procedimento(TipoMotivoDeDecisao.AnaliseDocumental),
                .. outraDecisao is { } outra ? [Procedimento(outra)] : Array.Empty<ProcedimentoDeRecursoDeclarado>(),
            ])).Value!;

    private static ProcedimentoDeRecursoDeclarado Procedimento(TipoMotivoDeDecisao tipo) =>
        ProcedimentoDeRecursoDeclarado.De(tipo, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia());

    private static EnvelopeReidratado ComAFase(EnvelopeReidratado original, FaseCronograma fase)
    {
        CronogramaDeclarado cronograma = original.Configuracao.Cronograma;
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComCronograma(
            original.Configuracao, new(cronograma.Localidade, cronograma.AlgoritmoContagemPrazo, [fase]));

        return new(configuracao, original.Dados, original.HashDocumento, original.FusoHorario, original.Retificacao,
            original.Conformidade, original.DadosDeCatalogo);
    }
}
