namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.Globalization;

public static class MensagensDaVerificacaoDoArquivo
{
    private static readonly CultureInfo CulturaBrasileira = CultureInfo.GetCultureInfo("pt-BR");
    public const string EmVerificacao = "Arquivo em verificação. Isso costuma levar poucos segundos.";
    public const string ReenvioNecessario = "Não recebemos este arquivo. Envie-o novamente.";

    public static string DaRecusa(MotivoDeRecusaDoArquivo? motivo, string codigoDoFormato, long tamanhoMaximoBytes) => motivo switch
    {
        MotivoDeRecusaDoArquivo.TamanhoExcedido =>
            $"Este arquivo passa do tamanho máximo de {TamanhoFormatado(tamanhoMaximoBytes)} para este documento. Envie um arquivo menor.",
        MotivoDeRecusaDoArquivo.FormatoNaoCorresponde =>
            $"O conteúdo deste arquivo não corresponde ao formato {codigoDoFormato}. Envie o arquivo original.",
        MotivoDeRecusaDoArquivo.PdfComSenha => "Este PDF está protegido por senha. Envie o arquivo sem senha.",
        _ => "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.",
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
