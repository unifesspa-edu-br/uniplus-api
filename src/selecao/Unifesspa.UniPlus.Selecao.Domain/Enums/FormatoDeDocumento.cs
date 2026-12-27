namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Formato de um arquivo do processo. Catálogo fechado: PDF para o que se publica como está, DOCX e ODT para o que a pessoa pode
/// editar e ODS só para a planilha que o próprio sistema gera. Os valores são gravados; não se reordenam.
/// </summary>
public enum FormatoDeDocumento
{
    [CodigoDeContrato("DOCX", "DOCX", Descricao = "Documento de texto em formato DOCX.")]
    Docx = 1,
    [CodigoDeContrato("ODT", "ODT", Descricao = "Documento de texto em formato ODT.")]
    Odt = 2,
    [CodigoDeContrato("PDF", "PDF", Descricao = "Documento em formato PDF.")]
    Pdf = 3,
    [CodigoDeContrato("ODS", "ODS", Descricao = "Planilha em formato ODS, gerada pelo sistema.")]
    Ods = 4,
}
