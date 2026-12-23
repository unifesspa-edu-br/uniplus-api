namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using System.Security.Cryptography;

/// <summary>
/// A prova de quais arquivos de um documento foram analisados: a quantidade e um SHA-256 sobre o conjunto deles. O SHA-256 de cada
/// arquivo está no comprovante do envio; guardar só o do conjunto tem tamanho fixo, por mais arquivos que o documento tenha.
/// </summary>
/// <param name="Quantidade">Quantos arquivos o documento tinha.</param>
/// <param name="Sha256DoConjunto">O SHA-256 do conjunto, em hexadecimal; nulo quando nenhum arquivo foi apresentado.</param>
public sealed record ArquivosAnalisados(int Quantidade, string? Sha256DoConjunto)
{
    /// <summary>
    /// O SHA-256 dos SHA-256 dos arquivos, em bytes, um depois do outro em ordem crescente e mantidos os repetidos. A ordem em que
    /// chegam não altera o valor. Mudar o cálculo impede conferir o que já está gravado.
    /// </summary>
    public static ArquivosAnalisados De(IReadOnlyCollection<string> sha256DosArquivos)
    {
        ArgumentNullException.ThrowIfNull(sha256DosArquivos);
        if (sha256DosArquivos.Count == 0)
        {
            return new(0, null);
        }

        byte[] emOrdem = [.. sha256DosArquivos.Order(StringComparer.OrdinalIgnoreCase).SelectMany(Convert.FromHexString)];
        return new(sha256DosArquivos.Count, Convert.ToHexStringLower(SHA256.HashData(emOrdem)));
    }
}
