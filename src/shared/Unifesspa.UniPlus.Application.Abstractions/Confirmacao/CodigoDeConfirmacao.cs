namespace Unifesspa.UniPlus.Application.Abstractions.Confirmacao;

using System.Globalization;
using System.Security.Cryptography;

/// <summary>O código que a pessoa recebe e digita para confirmar que o recebeu: oito algarismos sorteados.</summary>
public static class CodigoDeConfirmacao
{
    public const int Digitos = 8;

    public static string Gerar() =>
        RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8", CultureInfo.InvariantCulture);

    public static bool TemAForma(string? texto) =>
        texto is { Length: Digitos } && texto.All(char.IsAsciiDigit);
}
