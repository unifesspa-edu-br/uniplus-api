namespace Unifesspa.UniPlus.Selecao.Infrastructure;

using System.Text;

/// <summary>
/// O que de um texto vai para um arquivo gerado pelo sistema, em qualquer formato: nome e motivo são escritos por pessoas e podem trazer
/// caracteres que não se veem ou que mudam a ordem de leitura.
/// </summary>
internal static class TextoDoArquivoGerado
{
    internal static string SoOsCaracteresQueAparecem(string texto)
    {
        StringBuilder visivel = new(texto.Length);

        foreach (Rune caractere in texto.EnumerateRunes().Where(PodeAparecer))
        {
            visivel.Append(Rune.IsWhiteSpace(caractere) ? " " : caractere.ToString());
        }

        return visivel.ToString();
    }

    // Quebra de linha e tabulação também são caracteres de controle, mas viram espaço para não juntar palavras.
    private static bool PodeAparecer(Rune caractere) =>
        Rune.IsWhiteSpace(caractere) || (!Rune.IsControl(caractere) && !MudaADirecaoDoTexto(caractere));

    // Marcas, sobreposições e isolamentos de direção do Unicode. Os caracteres que juntam ou separam letras
    // (U+200C e U+200D) ficam de fora porque fazem parte da escrita de nomes legítimos.
    private static bool MudaADirecaoDoTexto(Rune caractere) =>
        caractere.Value is 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
}
