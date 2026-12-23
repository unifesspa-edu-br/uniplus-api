namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

public static class PedidoDeReenvioErrors
{
    public static DomainError ListaNaoInformada() => new(CodigosDeValidacao.Obrigatorio,
        "Informe os pedidos de reenvio. Envie a lista vazia quando não houver pedido.");

    public static DomainError ItemDesconhecido() =>
        new(PedidoDeReenvioErrorCodes.ItemDesconhecido, "Este item não faz parte do cadastro.");

    public static DomainError ItemRepetido() => new(PedidoDeReenvioErrorCodes.ItemRepetido, "Faça um só pedido para cada item.");

    public static DomainError TextoInvalido() => new(PedidoDeReenvioErrorCodes.TextoInvalido,
        "A explicação tem no máximo 500 caracteres e não aceita caracteres de controle.");

    public static DomainError JaRegistrado() =>
        new(PedidoDeReenvioErrorCodes.JaRegistrado, "O reenvio deste item já foi pedido. Aguarde o novo envio da pessoa.");

    public static DomainError QuantidadeAcimaDoLimite(int maximo) =>
        new(PedidoDeReenvioErrorCodes.QuantidadeAcimaDoLimite, $"Cada conclusão aceita no máximo {maximo} pedidos.");
}
