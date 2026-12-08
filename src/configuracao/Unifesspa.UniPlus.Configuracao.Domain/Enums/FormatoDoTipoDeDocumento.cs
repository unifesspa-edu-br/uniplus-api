namespace Unifesspa.UniPlus.Configuracao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum FormatoDoTipoDeDocumento
{
    [CodigoDeContrato("PDF", "Documento PDF")]
    Pdf = 1,
    [CodigoDeContrato("JPEG", "Imagem JPEG")]
    Jpeg,
    [CodigoDeContrato("PNG", "Imagem PNG")]
    Png,
    [CodigoDeContrato("DOCX", "Documento Word")]
    Docx,
    [CodigoDeContrato("ODT", "Documento OpenDocument")]
    Odt,
    [CodigoDeContrato("XLSX", "Planilha Excel")]
    Xlsx,
    [CodigoDeContrato("ODS", "Planilha OpenDocument")]
    Ods,
}
