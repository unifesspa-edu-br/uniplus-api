namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A média ponderada exata é a soma ponderada dividida pela soma dos pesos, sem arredondar.</summary>
public sealed record MediaPonderada
{
    public decimal SomaPonderada { get; }
    public decimal SomaDosPesos { get; }
    public decimal Valor => SomaPonderada / SomaDosPesos;

    public MediaPonderada(decimal somaPonderada, decimal somaDosPesos)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(somaPonderada);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(somaDosPesos);
        SomaPonderada = somaPonderada;
        SomaDosPesos = somaDosPesos;
    }
}
