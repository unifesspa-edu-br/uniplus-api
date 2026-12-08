namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>O predicado disponível para conferência e a regra montada, quando possível.</summary>
public sealed record RegraPadraoLida(PredicadoDnf? Quando, RegraDerivacao? Montada)
{
    public static IReadOnlyList<RegraPadraoLida> DasGravadas(IEnumerable<RegraDerivacao> regras) =>
        [.. regras.Select(static regra => new RegraPadraoLida(regra.Quando, regra))];
}
