namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Por que o PDF não foi gerado. Quem chama decide por ele se tenta de novo mais tarde ou desiste.</summary>
public enum MotivoDaFalhaNaGeracaoDoPdf
{
    /// <summary>O ambiente não tem o endereço do serviço que gera PDF.</summary>
    NaoConfigurado,

    /// <summary>O serviço não atendeu: falha de conexão, sobrecarga ou erro interno dele.</summary>
    Indisponivel,

    /// <summary>A conversão passou do tempo permitido.</summary>
    TempoEsgotado,

    /// <summary>O serviço recusou o pedido; repetir o mesmo pedido daria a mesma recusa.</summary>
    PedidoRecusado,

    /// <summary>O serviço respondeu algo que não é um PDF aceitável.</summary>
    RespostaInvalida,

    /// <summary>O documento passa do tamanho que o serviço aceita e precisa ser dividido.</summary>
    DocumentoGrandeDemais,

    /// <summary>O PDF descumpre regra de acessibilidade, ou o serviço não confirmou que ele cumpre todas.</summary>
    AcessibilidadeDescumprida,
}
