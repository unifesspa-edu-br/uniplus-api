namespace Unifesspa.UniPlus.ArquivosEnviados;

public enum VeredictoDoConteudo
{
    Valido,
    Diverge,
    ContemConteudoExecutavel,
}

public static class ConteudoDoArquivo
{
    public static VeredictoDoConteudo Conferir(FormatoDeArquivo formato, byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return formato switch
        {
            FormatoDeArquivo.Pdf => !AssinaturaDoPdf.Confere(conteudo) ? VeredictoDoConteudo.Diverge :
                ConteudoExecutavelDoPdf.Contem(conteudo) ? VeredictoDoConteudo.ContemConteudoExecutavel : VeredictoDoConteudo.Valido,
            FormatoDeArquivo.Docx or FormatoDeArquivo.Xlsx or FormatoDeArquivo.Odt or FormatoDeArquivo.Ods =>
                PacoteDeDocumentoEditavel.Validar(formato, conteudo),
            _ => throw new ArgumentOutOfRangeException(nameof(formato)),
        };
    }
}
