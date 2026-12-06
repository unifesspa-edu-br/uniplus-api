namespace Unifesspa.UniPlus.Configuracao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum FormatoDoArquivoDoModelo
{
    [CodigoDeContrato("PDF", "PDF")]
    Pdf = 1,
    [CodigoDeContrato("DOCX", "DOCX")]
    Docx = 2,
    [CodigoDeContrato("XLSX", "XLSX")]
    Xlsx = 3,
    [CodigoDeContrato("ODT", "ODT")]
    Odt = 4,
    [CodigoDeContrato("ODS", "ODS")]
    Ods = 5,
}
