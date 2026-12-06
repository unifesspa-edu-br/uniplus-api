namespace Unifesspa.UniPlus.Configuracao.Domain.Enums;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public static class FormatosDoArquivoDoModelo
{
    public static FormatoDeArquivo ParaFormatoDeArquivo(FormatoDoArquivoDoModelo formato) => formato switch
    {
        FormatoDoArquivoDoModelo.Pdf => FormatoDeArquivo.Pdf,
        FormatoDoArquivoDoModelo.Docx => FormatoDeArquivo.Docx,
        FormatoDoArquivoDoModelo.Xlsx => FormatoDeArquivo.Xlsx,
        FormatoDoArquivoDoModelo.Odt => FormatoDeArquivo.Odt,
        FormatoDoArquivoDoModelo.Ods => FormatoDeArquivo.Ods,
        _ => throw new ArgumentOutOfRangeException(nameof(formato)),
    };
}
