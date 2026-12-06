namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class FormatosDoContratoDoVerificador
{
    public static FormatoDoArquivo ParaContrato(FormatoDeArquivo formato) => formato switch
    {
        FormatoDeArquivo.Pdf => FormatoDoArquivo.Pdf,
        FormatoDeArquivo.Docx => FormatoDoArquivo.Docx,
        FormatoDeArquivo.Xlsx => FormatoDoArquivo.Xlsx,
        FormatoDeArquivo.Odt => FormatoDoArquivo.Odt,
        FormatoDeArquivo.Ods => FormatoDoArquivo.Ods,
        _ => throw new ArgumentOutOfRangeException(nameof(formato), formato, "Formato que o verificador não conhece."),
    };

    public static FormatoDeArquivo? DoContrato(FormatoDoArquivo? formato) => formato switch
    {
        FormatoDoArquivo.Pdf => FormatoDeArquivo.Pdf,
        FormatoDoArquivo.Docx => FormatoDeArquivo.Docx,
        FormatoDoArquivo.Xlsx => FormatoDeArquivo.Xlsx,
        FormatoDoArquivo.Odt => FormatoDeArquivo.Odt,
        FormatoDoArquivo.Ods => FormatoDeArquivo.Ods,
        _ => null,
    };
}
