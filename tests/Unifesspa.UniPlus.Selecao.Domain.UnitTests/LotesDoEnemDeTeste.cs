namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LotesDoEnemDeTeste
{
    public static IReadOnlyList<LinhaEmConflito> LinhasEmConflito(
        IReadOnlyList<ResultadoDaAreaNoRetorno> areas, params int[] numerosDasLinhas) =>
        [.. numerosDasLinhas.Select(numero => new LinhaEmConflito(numero, $"24{(uint)numero:D10}", areas))];
}
