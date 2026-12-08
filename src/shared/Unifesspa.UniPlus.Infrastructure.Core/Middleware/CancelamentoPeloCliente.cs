namespace Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using Microsoft.Extensions.Hosting;

/// <summary>Decide se uma exceção é o cancelamento do pedido pelo próprio cliente. Na dúvida, é erro (ADR-0189).</summary>
public sealed class CancelamentoPeloCliente(IHostApplicationLifetime aplicacao)
{
    internal bool Causou(Exception excecao, CancellationToken tokenDoPedido) =>
        tokenDoPedido.IsCancellationRequested &&
        !aplicacao.ApplicationStopping.IsCancellationRequested &&
        excecao is OperationCanceledException cancelamento &&
        cancelamento.CancellationToken == tokenDoPedido;
}
