namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

internal static class LimitesDoPedidoDeEmail
{
    internal static DateTimeOffset LimiteDeExpiracaoDoPedido(DateTimeOffset agora, TimeSpan prazo) => agora - prazo;
}
