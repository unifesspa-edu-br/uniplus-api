namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class FalhaNaCifraDoPedidoDeEmailException : Exception
{
    public FalhaNaCifraDoPedidoDeEmailException() : base("Falha ao cifrar o pedido de e-mail.") { }
}
