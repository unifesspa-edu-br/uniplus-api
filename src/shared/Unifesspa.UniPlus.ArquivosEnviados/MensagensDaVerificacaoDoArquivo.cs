namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.Globalization;

public static class MensagensDaVerificacaoDoArquivo
{
    public const string EmVerificacao = "Arquivo em verificação. Isso costuma levar poucos segundos.";
    public const string ReenvioNecessario = "Não recebemos este arquivo. Envie-o novamente.";

    public static string DaRecusa(MotivoDeRecusaDoArquivo? motivo, string codigoDoFormato, long tamanhoMaximoBytes) => motivo switch
    {
        MotivoDeRecusaDoArquivo.TamanhoExcedido =>
            $"Este arquivo passa do tamanho máximo de {MegabytesDe(tamanhoMaximoBytes)} MB para este documento. Envie um arquivo menor.",
        MotivoDeRecusaDoArquivo.FormatoNaoCorresponde =>
            $"O conteúdo deste arquivo não corresponde ao formato {codigoDoFormato}. Envie o arquivo original.",
        MotivoDeRecusaDoArquivo.PdfComSenha => "Este PDF está protegido por senha. Envie o arquivo sem senha.",
        _ => "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.",
    };

    public static string MegabytesDe(long bytes) => (bytes / (1024 * 1024.0)).ToString("0.##", CultureInfo.InvariantCulture);
}
