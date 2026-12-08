namespace Unifesspa.UniPlus.ArquivosEnviados;

public static class LimiteDoTamanhoDoArquivo
{
    public const long TetoAbsolutoBytes = 20 * 1024 * 1024;

    public static string? Recusa(long informado) => informado > TetoAbsolutoBytes
        ? $"O tamanho máximo informado ({MensagensDaVerificacaoDoArquivo.TamanhoFormatado(informado)}) passa do limite de {MensagensDaVerificacaoDoArquivo.TamanhoFormatado(TetoAbsolutoBytes)} que o sistema aceita."
        : null;
}
