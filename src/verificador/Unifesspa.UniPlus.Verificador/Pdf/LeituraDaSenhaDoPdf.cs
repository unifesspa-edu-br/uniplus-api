namespace Unifesspa.UniPlus.Verificador.Pdf;

using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;

/// <summary>
/// A conferência da senha feita dentro do processo filho: abre o PDF e responde pelo código de saída
/// (ver <see cref="ProcessoDeLeitura"/>).
/// </summary>
internal static class LeituraDaSenhaDoPdf
{
    /// <summary>O primeiro argumento do executável que pede esta leitura; o segundo é o caminho do arquivo.</summary>
    public const string Comando = "conferir-senha-do-pdf";

    public const int AbreSemSenha = 10;
    public const int PedeSenha = 11;

    /// <summary>Não é resposta sobre o documento: o arquivo não pôde ser aberto pelo processo.</summary>
    public const int ArquivoInacessivel = 1;

    public static int Conferir(string caminho)
    {
        try
        {
            using FileStream pdf = File.OpenRead(caminho);
            return ExigeSenhaParaAbrir(pdf) ? PedeSenha : AbreSemSenha;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ArquivoInacessivel;
        }
    }

    /// <summary>
    /// A senha vazia é tentada: o PDF protegido só contra edição ou impressão abre com ela e segue. O PDF que a PdfPig
    /// não consegue ler por outro motivo não é recusado aqui; quem decide sobre ele é o antivírus.
    /// </summary>
    public static bool ExigeSenhaParaAbrir(Stream pdf)
    {
        try
        {
            using PdfDocument documento = PdfDocument.Open(pdf, new ParsingOptions { Passwords = [string.Empty] });
            return false;
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            return ex is PdfDocumentEncryptedException;
        }
    }
}
