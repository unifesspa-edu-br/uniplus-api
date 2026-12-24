namespace Unifesspa.UniPlus.Infrastructure.Core.Pagination;

using System.Globalization;

/// <summary>
/// O número inteiro sem sinal que viaja no ponto de continuação do cursor. O texto que não é um número assim é defeito do cursor, nunca
/// um valor padrão.
/// </summary>
public static class NumeroDoCursor
{
    public static string Escrever(int numero) => numero.ToString(CultureInfo.InvariantCulture);

    /// <exception cref="CursorAnchorMismatchException">O texto não é um número inteiro sem sinal.</exception>
    public static int Ler(string texto) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out int numero)
            ? numero
            : throw new CursorAnchorMismatchException();
}
