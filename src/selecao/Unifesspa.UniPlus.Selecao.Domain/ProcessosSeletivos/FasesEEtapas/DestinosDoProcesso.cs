namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As chaves locais de fase e de etapa que o processo declara, e o que se sabe delas para resolver as referências da pré-análise:
/// quais existem, quais a leitura do documento recusou, e se uma referência volta a quem a fez.
/// </summary>
internal sealed record DestinosDoProcesso
{
    internal const string ListaDasFases = "fases";
    internal const string ListaDasEtapas = "etapas";

    private readonly OrigemNoDocumento _origem;

    private DestinosDoProcesso(IReadOnlySet<string> fases, IReadOnlyDictionary<string, EtapaProcesso> etapas, OrigemNoDocumento origem)
    {
        Fases = fases;
        Etapas = etapas;
        _origem = origem;
    }

    internal IReadOnlySet<string> Fases { get; }

    internal IReadOnlyDictionary<string, EtapaProcesso> Etapas { get; }

    internal static DestinosDoProcesso De(ConfiguracaoDeclarada configuracao, IEnumerable<EtapaProcesso> etapas) => new(
        configuracao.Cronograma.CronogramaFases.Select(static fase => fase.Chave.Valor).ToHashSet(StringComparer.Ordinal),
        etapas.GroupBy(static etapa => etapa.Chave.Valor, StringComparer.Ordinal).ToDictionary(static grupo => grupo.Key, static grupo => grupo.First(), StringComparer.Ordinal),
        configuracao.Origem);

    internal static bool IndicadaParaPreAnalise(string chave, IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas) =>
        fases.Any(f => f.EtapaDePreAnaliseChave == chave)
        || etapas.Any(e => e.Carater != CaraterEtapa.Conferencia && e.EtapaDePreAnaliseChave == chave);

    internal static bool IndicadaParaPreAnalisePorQualquerEtapa(string chave, IEnumerable<EtapaProcesso> etapas) =>
        etapas.Any(e => string.Equals(e.EtapaDePreAnaliseChave, chave, StringComparison.Ordinal));

    /// <summary>
    /// Se o destino não se sabe qual era: a chave não tem a forma de uma chave local, e a causa é a do formato, ou a leitura do
    /// documento recusou a fase ou a etapa da chave, ou a lista inteira.
    /// </summary>
    internal bool Indeterminada(string lista, string chave) =>
        ChaveLocal.Criar(chave).IsFailure || _origem.PartesRecusadas.Any(parte =>
            string.Equals(parte.Caminho, lista, StringComparison.Ordinal)
            && (parte.Chave is null || string.Equals(parte.Chave, chave, StringComparison.Ordinal)));

    /// <summary>Se a etapa <paramref name="destino"/> chega, seguindo as referências da pré-análise, à etapa <paramref name="origem"/> que a cita.</summary>
    internal bool FormaCircularidade(string origem, string destino) =>
        Alcancadas(destino).Contains(origem);

    private HashSet<string> Alcancadas(string inicio)
    {
        HashSet<string> alcancadas = new(StringComparer.Ordinal);
        Stack<string> pendentes = new([inicio]);
        while (pendentes.TryPop(out string? atual))
        {
            if (alcancadas.Add(atual))
            {
                EmpilharReferencias(atual, pendentes);
            }
        }

        return alcancadas;
    }

    private void EmpilharReferencias(string chave, Stack<string> pendentes)
    {
        if (!Etapas.TryGetValue(chave, out EtapaProcesso? etapa))
        {
            return;
        }

        foreach (string referencia in new[] { etapa.EtapaProdutoraChave, etapa.EtapaDePreAnaliseChave }.OfType<string>())
        {
            pendentes.Push(referencia);
        }
    }
}
