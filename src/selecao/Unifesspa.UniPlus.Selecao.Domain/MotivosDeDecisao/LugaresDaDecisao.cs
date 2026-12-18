namespace Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As fases e as etapas em que o processo pode decidir, as fases por ordem e depois as etapas por ordem. É o único
/// lugar que sabe se uma fase ou etapa existe no processo e quais tipos de decisão ela declara produzir, e a diferença
/// entre dois retratos dele diz quais saíram. Quando o retrato nasce de um documento lido, sabe também o que a leitura
/// recusou do que declara os tipos de decisão: o que se conclui de nenhum lugar declarar um tipo fica sem saber.
/// </summary>
public sealed class LugaresDaDecisao
{
    private readonly IReadOnlyList<FaseOuEtapaCitada> _partesRecusadas;

    private const string ListaDasFases = "fases";
    private const string ListaDasEtapas = "etapas";

    private LugaresDaDecisao(IReadOnlyList<LugarNoProcesso> lugares, IReadOnlyList<FaseOuEtapaCitada> partesRecusadas)
    {
        Lugares = lugares;
        _partesRecusadas = partesRecusadas;
        PartesRecusadasNaDeclaracaoDosTipos = [.. partesRecusadas, .. lugares.Where(static l => l.TiposDeDecisaoComParteRecusada).Select(static l => l.Citada)];
    }

    /// <summary>Os lugares do retrato, na ordem das fases e depois das etapas.</summary>
    internal IReadOnlyList<LugarNoProcesso> Lugares { get; }

    /// <summary>
    /// Se a leitura recusou uma fase ou uma etapa inteira, ou a lista dos tipos de decisão de uma delas: não se sabe quais
    /// lugares declaram um tipo, e nenhuma regra conclui que nenhum o declara.
    /// </summary>
    internal bool DeclaracaoDosTiposComParteRecusada => PartesRecusadasNaDeclaracaoDosTipos.Count > 0;

    internal IReadOnlyList<FaseOuEtapaCitada> PartesRecusadasNaDeclaracaoDosTipos { get; }

    /// <summary>Retrato dos lugares nas fases e etapas informadas, sem parte recusada.</summary>
    public static LugaresDaDecisao Das(IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas) =>
        Das(fases, etapas, OrigemNoDocumento.Identidade);

    /// <summary>Retrato dos lugares da configuração declarada, com o que a leitura do documento recusou.</summary>
    public static LugaresDaDecisao Da(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return Das(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, configuracao.Origem);
    }

    private static LugaresDaDecisao Das(IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas, OrigemNoDocumento origem)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        FaseCronograma[] fasesOrdenadas = [.. OrdemDaConfiguracao.Fases(fases)];
        EtapaProcesso[] etapasOrdenadas = [.. OrdemDaConfiguracao.Etapas(etapas)];
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(fasesOrdenadas, origem);
        EtapasDoProcesso avaliacao = EtapasDoProcesso.Das(etapasOrdenadas, origem);
        return new([.. LugaresDasFases(fasesOrdenadas, cronograma, origem), .. LugaresDasEtapas(etapasOrdenadas, avaliacao, origem)],
            [.. cronograma.FasesRecusadasPelaLeitura, .. avaliacao.EtapasRecusadasPelaLeitura]);
    }

    private static IEnumerable<LugarNoProcesso> LugaresDasFases(FaseCronograma[] fases, CronogramaDoProcesso cronograma, OrigemNoDocumento origem) =>
        fases.Select((fase, posicao) => new LugarNoProcesso(
            LugarDaDecisao.DaFase(fase.TipoFaseOrigemId), fase.Id, $"A fase {fase.Citacao}", fase.TiposDeDecisao.ToHashSet(),
            TiposRecusadosEm(origem, ListaDasFases, posicao), cronograma.Fases[posicao].Citada));

    private static IEnumerable<LugarNoProcesso> LugaresDasEtapas(EtapaProcesso[] etapas, EtapasDoProcesso avaliacao, OrigemNoDocumento origem) =>
        etapas.Select((etapa, posicao) => new LugarNoProcesso(
            LugarDaDecisao.DaEtapa(etapa.Id), etapa.Id, $"A etapa '{etapa.Nome}'", etapa.TiposDeDecisao.ToHashSet(),
            TiposRecusadosEm(origem, ListaDasEtapas, posicao), avaliacao.Etapas[posicao].Citada));

    internal LugaresDaDecisao ComAvaliacoesIniciadas(DeclaracoesAusentesEmFasesProtegidas ausentes)
    {
        ArgumentNullException.ThrowIfNull(ausentes);
        return new([.. Lugares.Select(lugar => lugar with { AvaliacaoIniciada = ausentes.AvaliacaoComecouEm(lugar.Lugar) })], _partesRecusadas);
    }

    public bool Contem(LugarDaDecisao lugar) => Lugares.Any(l => l.Lugar == lugar);

    /// <summary>Se o lugar existe no processo e declara produzir decisões do tipo.</summary>
    public bool Declara(LugarDaDecisao lugar, TipoMotivoDeDecisao tipo) =>
        Lugares.Any(l => l.Lugar == lugar && l.TiposDeDecisao.Contains(tipo));

    /// <summary>
    /// O lugar da fase ou etapa de identidade dada: duas fases de mesma origem são dois lugares no retrato, cada um com os tipos que
    /// a sua própria declaração traz.
    /// </summary>
    internal LugarNoProcesso? DaLinha(Guid linhaId) => Lugares.FirstOrDefault(l => l.Linha == linhaId);

    /// <summary>Os lugares que declaram produzir decisões do tipo, na ordem do retrato.</summary>
    internal IEnumerable<LugarNoProcesso> QueDeclaram(TipoMotivoDeDecisao tipo) => Lugares.Where(l => l.TiposDeDecisao.Contains(tipo));

    /// <summary>Os lugares deste retrato que o retrato posterior não traz.</summary>
    internal IEnumerable<LugarDaDecisao> AusentesEm(LugaresDaDecisao depois)
    {
        ArgumentNullException.ThrowIfNull(depois);

        return Lugares.Where(l => !depois.Contem(l.Lugar)).Select(static l => l.Lugar);
    }

    private static bool TiposRecusadosEm(OrigemNoDocumento origem, string lista, int posicao) =>
        origem.PartesRecusadasDe($"{lista}[{posicao}]").Contains(TiposDeDecisaoDeclarados.Campo);
}

/// <summary>
/// Um lugar da decisão com a identidade da fase ou etapa que o declara, o nome dele na mensagem, os tipos de decisão que declara e se a leitura recusou parte da lista
/// deles: então os tipos declarados são só os aceitos, e o lugar pode declarar outros que não se sabe quais são.
/// </summary>
internal sealed record LugarNoProcesso(
    LugarDaDecisao Lugar, Guid Linha, string Descricao, IReadOnlySet<TipoMotivoDeDecisao> TiposDeDecisao, bool TiposDeDecisaoComParteRecusada, FaseOuEtapaCitada Citada)
{
    internal bool AvaliacaoIniciada { get; init; }

    internal bool Declara(TipoMotivoDeDecisao tipo) => TiposDeDecisao.Contains(tipo);
}
