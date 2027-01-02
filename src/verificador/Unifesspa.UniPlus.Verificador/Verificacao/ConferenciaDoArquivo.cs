namespace Unifesspa.UniPlus.Verificador.Verificacao;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>As conferências do conteúdo que não dependem do antivírus.</summary>
public static class ConferenciaDoArquivo
{
    /// <summary>Quantos bytes do início bastam para reconhecer os formatos.</summary>
    public const int BytesDeAssinatura = 8;

    private static readonly byte[] AssinaturaZip = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] AssinaturaJpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] AssinaturaPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>O conteúdo começa com a assinatura do formato declarado.</summary>
    public static bool FormatoCorresponde(FormatoDoArquivo declarado, ReadOnlySpan<byte> inicio) =>
        declarado switch
        {
            FormatoDoArquivo.Pdf => AssinaturaDoPdf.Confere(inicio),
            FormatoDoArquivo.Jpeg => inicio.StartsWith(AssinaturaJpeg),
            FormatoDoArquivo.Png => inicio.StartsWith(AssinaturaPng),
            FormatoDoArquivo.Docx or FormatoDoArquivo.Xlsx or FormatoDoArquivo.Odt or FormatoDoArquivo.Ods => inicio.StartsWith(AssinaturaZip),
            _ => false,
        };
}
