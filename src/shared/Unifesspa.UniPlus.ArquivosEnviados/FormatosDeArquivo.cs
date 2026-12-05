namespace Unifesspa.UniPlus.ArquivosEnviados;

public static class FormatosDeArquivo
{
    public static FormatoDeArquivo? DoTipoDeMidia(string? tipoDeMidia)
    {
        string tipo = (tipoDeMidia ?? string.Empty).Trim();
        foreach (FormatoDeArquivo formato in Enum.GetValues<FormatoDeArquivo>())
        {
            if (string.Equals(tipo, TipoDeMidia(formato), StringComparison.OrdinalIgnoreCase))
            {
                return formato;
            }
        }

        return null;
    }

    public static string TipoDeMidia(FormatoDeArquivo formato) => formato switch
    {
        FormatoDeArquivo.Docx => TiposDeMidiaDeArquivo.Docx,
        FormatoDeArquivo.Odt => TiposDeMidiaDeArquivo.Odt,
        FormatoDeArquivo.Pdf => TiposDeMidiaDeArquivo.Pdf,
        FormatoDeArquivo.Xlsx => TiposDeMidiaDeArquivo.Xlsx,
        FormatoDeArquivo.Ods => TiposDeMidiaDeArquivo.Ods,
        _ => throw new ArgumentOutOfRangeException(nameof(formato)),
    };

    public static string Extensao(FormatoDeArquivo formato) => formato switch
    {
        FormatoDeArquivo.Docx => "docx",
        FormatoDeArquivo.Odt => "odt",
        FormatoDeArquivo.Pdf => "pdf",
        FormatoDeArquivo.Xlsx => "xlsx",
        FormatoDeArquivo.Ods => "ods",
        _ => throw new ArgumentOutOfRangeException(nameof(formato)),
    };
}
