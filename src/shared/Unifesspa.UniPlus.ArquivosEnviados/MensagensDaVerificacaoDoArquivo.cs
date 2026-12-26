namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.Globalization;

public static class MensagensDaVerificacaoDoArquivo
{
    private static readonly CultureInfo CulturaBrasileira = CultureInfo.GetCultureInfo("pt-BR");
    public const string EmVerificacao = "Arquivo em verificação. Isso costuma levar poucos segundos.";
    public const string NaoRecebido = "Não recebemos este arquivo.";
    public const string ReenvioNecessario = $"{NaoRecebido} Envie-o novamente.";
    private const string NaoEOArquivoGerado =
        "Este arquivo não corresponde ao PDF que o sistema gerou para esta parte da lista. Ele pode ser outro arquivo, ter sido " +
        "alterado ou ter sido assinado em um programa que grava o arquivo de novo, como o Adobe Acrobat Reader.";

    /// <summary>Por que o arquivo foi recusado e o que enviar no lugar dele, para quem ainda pode enviar.</summary>
    public static string DaRecusa(MotivoDeRecusaDoArquivo? motivo, string codigoDoFormato, long tamanhoMaximoBytes) =>
        $"{ExplicacaoDaRecusa(motivo, codigoDoFormato, tamanhoMaximoBytes)} {OrientacaoDoNovoEnvio(motivo)}";

    /// <summary>Só por que o arquivo foi recusado, para quem não pode mais enviar outro.</summary>
    public static string ExplicacaoDaRecusa(MotivoDeRecusaDoArquivo? motivo, string codigoDoFormato, long tamanhoMaximoBytes) => motivo switch
    {
        MotivoDeRecusaDoArquivo.TamanhoExcedido =>
            $"Este arquivo passa do tamanho máximo de {TamanhoFormatado(tamanhoMaximoBytes)} para este documento.",
        MotivoDeRecusaDoArquivo.FormatoNaoCorresponde => $"O conteúdo deste arquivo não corresponde ao formato {codigoDoFormato}.",
        MotivoDeRecusaDoArquivo.PdfComSenha => "Este PDF está protegido por senha.",
        MotivoDeRecusaDoArquivo.NaoEOArquivoGerado => NaoEOArquivoGerado,
        MotivoDeRecusaDoArquivo.SemAssinatura => "Este é o arquivo gerado, sem nada acrescentado.",
        _ => "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito.",
    };

    private static string OrientacaoDoNovoEnvio(MotivoDeRecusaDoArquivo? motivo) => motivo switch
    {
        MotivoDeRecusaDoArquivo.TamanhoExcedido => "Envie um arquivo menor.",
        MotivoDeRecusaDoArquivo.FormatoNaoCorresponde => "Envie o arquivo original.",
        MotivoDeRecusaDoArquivo.PdfComSenha => "Envie o arquivo sem senha.",
        MotivoDeRecusaDoArquivo.NaoEOArquivoGerado => "Baixe de novo o arquivo desta parte, assine pelo assinador do gov.br e envie.",
        MotivoDeRecusaDoArquivo.SemAssinatura => "Assine e devolva o arquivo assinado.",
        _ => "Envie outro arquivo.",
    };

    public const int BytesPorQuilobyte = 1024;
    public const int BytesPorMegabyte = BytesPorQuilobyte * BytesPorQuilobyte;

    public static string TamanhoFormatado(long bytes) => bytes >= BytesPorMegabyte
        ? $"{MegabytesDe(bytes)} MB"
        : bytes >= BytesPorQuilobyte
            ? $"{FormatarLimite(bytes, BytesPorQuilobyte)} KB"
            : $"{bytes.ToString(CulturaBrasileira)} bytes";

    public static string MegabytesDe(long bytes) => FormatarLimite(bytes, BytesPorMegabyte);
    private static string FormatarLimite(long bytes, int unidade) =>
        (decimal.Floor(bytes * 100m / unidade) / 100m).ToString("0.##", CulturaBrasileira);
}
