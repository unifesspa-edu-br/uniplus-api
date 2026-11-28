namespace Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A ordem em que os motivos de decisão saem na exportação do documento da configuração: pelo código do tipo de decisão,
/// pelo código do motivo normalizado (NFC), pelo tipo do lugar (fase antes de etapa) e pela identidade do lugar. É definida
/// aqui uma vez, para que a escrita do documento e a posição que a recusa aponta nele nunca divirjam.
/// </summary>
public static class OrdemDosMotivosNaExportacao
{
    private const string TipoFase = "FASE";
    private const string TipoEtapa = "ETAPA";

    public static IOrderedEnumerable<T> Ordenar<T>(
        IEnumerable<T> motivos,
        Func<T, TipoMotivoDeDecisao> tipo,
        Func<T, string> codigo,
        Func<T, LugarDaDecisao> lugar)
    {
        ArgumentNullException.ThrowIfNull(motivos);
        ArgumentNullException.ThrowIfNull(tipo);
        ArgumentNullException.ThrowIfNull(codigo);
        ArgumentNullException.ThrowIfNull(lugar);

        return motivos
            .OrderBy(m => tipo(m).Codigo(), StringComparer.Ordinal)
            .ThenBy(m => HashCanonicalComputer.NormalizeNfc(codigo(m)), StringComparer.Ordinal)
            .ThenBy(m => TipoDoLugar(lugar(m)), StringComparer.Ordinal)
            .ThenBy(m => IdDoLugar(lugar(m)));
    }

    /// <summary>"FASE" quando o lugar é uma fase, "ETAPA" quando é uma etapa.</summary>
    public static string TipoDoLugar(LugarDaDecisao lugar)
    {
        ArgumentNullException.ThrowIfNull(lugar);
        return lugar.FaseCanonicaOrigemId.HasValue ? TipoFase : TipoEtapa;
    }

    public static Guid IdDoLugar(LugarDaDecisao lugar)
    {
        ArgumentNullException.ThrowIfNull(lugar);
        return lugar.FaseCanonicaOrigemId ?? lugar.EtapaProcessoId.GetValueOrDefault();
    }
}
