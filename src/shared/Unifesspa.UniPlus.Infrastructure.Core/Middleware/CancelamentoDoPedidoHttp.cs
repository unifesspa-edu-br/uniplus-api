namespace Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using Microsoft.AspNetCore.Http;

internal sealed class CancelamentoDoPedidoHttp(CancellationToken token)
{
    internal CancellationToken Token { get; } = token;

    internal bool FoiDoCliente { get; private set; }

    internal void RegistrarComoDoCliente() => FoiDoCliente = true;

    internal static CancelamentoDoPedidoHttp De(HttpContext contexto)
    {
        CancelamentoDoPedidoHttp? pedido = contexto.Features.Get<CancelamentoDoPedidoHttp>();
        if (pedido is null)
        {
            pedido = new CancelamentoDoPedidoHttp(contexto.RequestAborted);
            contexto.Features.Set(pedido);
        }

        return pedido;
    }
}
