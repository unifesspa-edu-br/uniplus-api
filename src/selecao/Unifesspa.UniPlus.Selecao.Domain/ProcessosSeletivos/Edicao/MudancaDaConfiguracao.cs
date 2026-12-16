namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que uma edição muda nas coleções do processo. Coleção sem troca informada não muda. A raiz aplica
/// a mudança e vincula ao processo o que entra. Os planos a calculam antes de qualquer efeito.
/// </summary>
internal sealed record MudancaDaConfiguracao
{
    internal Troca<EtapaProcesso> Etapas { get; init; }

    internal Troca<FaseCronograma> CronogramaFases { get; init; }

    internal Troca<DocumentoExigido> DocumentosExigidos { get; init; }

    internal Troca<RegraDeComprovacao> RegrasDeComprovacao { get; init; }

    internal Troca<DadoColetado> Campos { get; init; }

    internal Troca<GrupoColetado> GruposColetados { get; init; }

    internal Troca<FormularioProcesso> Formularios { get; init; }

    internal Troca<TermoExigidoFormulario> TermosExigidos { get; init; }

    internal Troca<OpcaoDoDado> OpcoesDeclaradas { get; init; }

    internal Troca<LimitesDeEscolhasDoDado> LimitesDeEscolhas { get; init; }

    internal Troca<ConfiguracaoDerivacaoDado> RegrasDerivacao { get; init; }

    internal Troca<ConfiguracaoDistribuicaoVagas> DistribuicaoVagas { get; init; }

    internal Troca<CriterioDesempate> CriteriosDesempate { get; init; }

    /// <summary>A mudança que leva um processo sem coleções à configuração declarada: cada coleção entra inteira.</summary>
    internal static MudancaDaConfiguracao Adotando(ConfiguracaoDeclarada declarada)
    {
        ArgumentNullException.ThrowIfNull(declarada);

        return AdotandoAColeta(declarada.Coleta) with
        {
            Etapas = Entrando(declarada.Avaliacao.Etapas),
            CronogramaFases = Entrando(declarada.Cronograma.CronogramaFases),
            DocumentosExigidos = Entrando(declarada.Exigencias.DocumentosExigidos),
            RegrasDeComprovacao = Entrando(declarada.Exigencias.RegrasDeComprovacao),
            DistribuicaoVagas = Entrando(declarada.Vagas.DistribuicaoVagas),
            CriteriosDesempate = Entrando(declarada.Avaliacao.CriteriosDesempate),
        };
    }

    internal static MudancaDaConfiguracao AdotandoAColeta(ColetaDeclarada coleta) => new()
    {
        Campos = Entrando(coleta.Campos),
        GruposColetados = Entrando(coleta.GruposColetados),
        Formularios = Entrando(coleta.Formularios),
        TermosExigidos = Entrando(coleta.TermosExigidos),
        OpcoesDeclaradas = Entrando(coleta.OpcoesDeclaradas),
        LimitesDeEscolhas = Entrando(ConfiguracaoDasOpcoes.LimitesDeclarados(coleta.OpcoesDosDados)),
        RegrasDerivacao = Entrando(coleta.RegrasDerivacao),
    };

    private static Troca<T> Entrando<T>(IEnumerable<T> entram)
        where T : class, IParteDoProcesso => Troca.Acrescentando(entram);
}
