namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class VinculoDoPedidoDeEmailInvalidoException : Exception
{
    public VinculoDoPedidoDeEmailInvalidoException()
        : base("O conteúdo cifrado não corresponde ao pedido de e-mail.")
    {
    }
}
