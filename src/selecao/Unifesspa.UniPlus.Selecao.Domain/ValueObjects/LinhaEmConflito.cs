namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados da linha necessários para resolver o conflito.</summary>
public sealed record LinhaEmConflito(
    int NumeroDaLinha,
    string NumeroDeInscricaoNoEnem,
    IReadOnlyList<ResultadoDaAreaNoRetorno> Areas)
{
    public static LinhaEmConflito De(LinhaDeRetorno linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        return new LinhaEmConflito(linha.NumeroDaLinha, linha.NumeroDeInscricaoNoEnem, [.. linha.Areas]);
    }
}
