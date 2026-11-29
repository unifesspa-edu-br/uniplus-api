namespace Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>
/// O lugar em que o processo decide: uma fase, pelo tipo de fase de origem, ou uma etapa, pela identidade dela.
/// Tem sempre exatamente uma das duas identidades, e a igualdade é pelo valor.
/// </summary>
public sealed record LugarDaDecisao
{
    private LugarDaDecisao(Guid? tipoFaseOrigemId, Guid? etapaProcessoId)
    {
        TipoFaseOrigemId = tipoFaseOrigemId;
        EtapaProcessoId = etapaProcessoId;
    }

    /// <summary>O tipo de fase de origem, quando o lugar é uma fase; nulo quando é uma etapa.</summary>
    public Guid? TipoFaseOrigemId { get; }

    /// <summary>A etapa do processo, quando o lugar é uma etapa; nula quando é uma fase.</summary>
    public Guid? EtapaProcessoId { get; }

    public static LugarDaDecisao DaFase(Guid tipoFaseOrigemId)
    {
        GuardarIdentidade(tipoFaseOrigemId, nameof(tipoFaseOrigemId));
        return new(tipoFaseOrigemId, null);
    }

    public static LugarDaDecisao DaEtapa(Guid etapaProcessoId)
    {
        GuardarIdentidade(etapaProcessoId, nameof(etapaProcessoId));
        return new(null, etapaProcessoId);
    }

    private static void GuardarIdentidade(Guid identidade, string nome)
    {
        if (identidade == Guid.Empty)
        {
            throw new ArgumentException("O lugar da decisão deve ter a identidade da fase ou da etapa.", nome);
        }
    }
}
