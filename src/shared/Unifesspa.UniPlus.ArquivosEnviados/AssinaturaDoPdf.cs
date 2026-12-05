namespace Unifesspa.UniPlus.ArquivosEnviados;

public static class AssinaturaDoPdf
{
    public static bool Confere(ReadOnlySpan<byte> conteudo) => conteudo.StartsWith("%PDF-"u8);
}
