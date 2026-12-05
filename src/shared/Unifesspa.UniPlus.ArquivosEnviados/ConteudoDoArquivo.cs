namespace Unifesspa.UniPlus.ArquivosEnviados;

public enum VeredictoDoConteudo
{
    Valido,
    Diverge,
    ContemMacro,
}

public static class ConteudoDoArquivo
{
    public static VeredictoDoConteudo Conferir(FormatoDeArquivo formato, byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return formato switch
        {
            FormatoDeArquivo.Pdf => AssinaturaDoPdf.Confere(conteudo) ? VeredictoDoConteudo.Valido : VeredictoDoConteudo.Diverge,
            FormatoDeArquivo.Docx or FormatoDeArquivo.Xlsx or FormatoDeArquivo.Odt or FormatoDeArquivo.Ods =>
                PacoteDeDocumentoEditavel.Validar(formato, conteudo),
            _ => throw new ArgumentOutOfRangeException(nameof(formato)),
        };
    }
}
