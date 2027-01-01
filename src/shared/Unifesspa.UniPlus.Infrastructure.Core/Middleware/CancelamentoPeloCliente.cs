namespace Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

/// <summary>Decide se uma exceção é o cancelamento do pedido pelo próprio cliente. Na dúvida, é erro (ADR-0189).</summary>
public sealed class CancelamentoPeloCliente(IHostApplicationLifetime aplicacao)
{
    internal bool Causou(Exception excecao, CancellationToken tokenDoPedido) =>
        tokenDoPedido.IsCancellationRequested &&
        !aplicacao.ApplicationStopping.IsCancellationRequested &&
        (ParouComOSinal(excecao, tokenDoPedido) || InterrompeuOCorpo(excecao));

    private static bool ParouComOSinal(Exception excecao, CancellationToken tokenDoPedido) =>
        excecao is OperationCanceledException cancelamento && cancelamento.CancellationToken == tokenDoPedido;

    private static bool InterrompeuOCorpo(Exception excecao) =>
        excecao is BadHttpRequestException { StatusCode: StatusCodes.Status400BadRequest };
}
