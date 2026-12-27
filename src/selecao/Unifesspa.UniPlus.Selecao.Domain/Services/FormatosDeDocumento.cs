namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

using Unifesspa.UniPlus.ArquivosEnviados;

public static class FormatosDeDocumento
{
    public static FormatoDeDocumento? DoTipoDeMidia(string? tipoDeMidia) => FormatosDeArquivo.DoTipoDeMidia(tipoDeMidia) switch
    {
        FormatoDeArquivo.Docx => FormatoDeDocumento.Docx,
        FormatoDeArquivo.Odt => FormatoDeDocumento.Odt,
        FormatoDeArquivo.Pdf => FormatoDeDocumento.Pdf,
        _ => null,
    };

    public static FormatoDeArquivo ParaFormatoDeArquivo(FormatoDeDocumento formato) => formato switch
    {
        FormatoDeDocumento.Docx => FormatoDeArquivo.Docx,
        FormatoDeDocumento.Odt => FormatoDeArquivo.Odt,
        FormatoDeDocumento.Pdf => FormatoDeArquivo.Pdf,
        FormatoDeDocumento.Ods => FormatoDeArquivo.Ods,
        _ => throw new ArgumentOutOfRangeException(nameof(formato)),
    };
}
