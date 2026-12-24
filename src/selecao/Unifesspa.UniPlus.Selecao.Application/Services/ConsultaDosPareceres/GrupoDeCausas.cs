namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O valor que identifica um conjunto exato de causas de eliminação dentro de um cálculo. O registro do parecer só aceita, no mesmo pedido,
/// pessoas eliminadas pelas mesmas causas.
/// </summary>
internal static class GrupoDeCausas
{
    /// <returns>Nulo quando não há causa.</returns>
    internal static string? De(IReadOnlySet<CausaDaEliminacao> causas) => causas.Count == 0
        ? null
        : string.Join('_', causas
            .OrderBy(static causa => causa.Situacao.Codigo(), StringComparer.Ordinal).ThenBy(static causa => causa.PosicaoDaRegra)
            .Select(static causa => string.Create(CultureInfo.InvariantCulture, $"{causa.Situacao.Codigo()}-{causa.PosicaoDaRegra}")));
}
