namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using System.Diagnostics.CodeAnalysis;

/// <summary>Normalização das extremidades dos campos textuais.</summary>
public static class NormalizacaoDoCampoTextual
{
    [return: NotNullIfNotNull(nameof(valor))]
    public static string? Aparar(string? valor) => valor?.Trim();
}
