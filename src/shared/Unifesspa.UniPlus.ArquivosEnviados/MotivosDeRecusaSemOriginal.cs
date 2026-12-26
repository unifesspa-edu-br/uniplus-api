namespace Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>Motivos de recusa de arquivo enviado sem comparação com um original.</summary>
public static class MotivosDeRecusaSemOriginal
{
    /// <summary>Valores admitidos na verificação sem comparação.</summary>
    public static IReadOnlyList<MotivoDeRecusaDoArquivo> Valores { get; } = Array.AsReadOnly<MotivoDeRecusaDoArquivo>(
    [
        MotivoDeRecusaDoArquivo.TamanhoExcedido,
        MotivoDeRecusaDoArquivo.FormatoNaoCorresponde,
        MotivoDeRecusaDoArquivo.PdfComSenha,
        MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca,
    ]);
}
