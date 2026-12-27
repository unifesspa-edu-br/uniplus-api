namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// O PDF não pôde ser gerado. A mensagem é fixa por motivo e nunca traz texto do documento nem da resposta do serviço.
/// </summary>
public sealed class FalhaNaGeracaoDoPdfException(MotivoDaFalhaNaGeracaoDoPdf motivo, Exception? causa)
    : Exception(MensagemDe(motivo), causa)
{
    public MotivoDaFalhaNaGeracaoDoPdf Motivo { get; } = motivo;

    private static string MensagemDe(MotivoDaFalhaNaGeracaoDoPdf motivo) => motivo switch
    {
        MotivoDaFalhaNaGeracaoDoPdf.NaoConfigurado => "O serviço que gera PDF não está configurado neste ambiente.",
        MotivoDaFalhaNaGeracaoDoPdf.Indisponivel => "O serviço que gera PDF está indisponível.",
        MotivoDaFalhaNaGeracaoDoPdf.TempoEsgotado => "A geração do PDF passou do tempo permitido.",
        MotivoDaFalhaNaGeracaoDoPdf.PedidoRecusado => "O serviço que gera PDF recusou o pedido.",
        MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida => "O serviço que gera PDF não devolveu um PDF aceitável.",
        MotivoDaFalhaNaGeracaoDoPdf.DocumentoGrandeDemais => "O documento é grande demais para gerar o PDF.",
        MotivoDaFalhaNaGeracaoDoPdf.AcessibilidadeDescumprida =>
            "O PDF descumpre regra de acessibilidade ou o serviço não confirmou que cumpre todas.",
        _ => throw new ArgumentOutOfRangeException(nameof(motivo), motivo, "Motivo de falha desconhecido."),
    };
}
