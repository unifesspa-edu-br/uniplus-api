namespace Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

/// <summary>Decide se uma exceção é o cancelamento do pedido pelo próprio cliente. Na dúvida, é erro (ADR-0189).</summary>
public sealed class CancelamentoPeloCliente(IHostApplicationLifetime aplicacao, TimeProvider relogio)
{
    internal static readonly TimeSpan LimiteDaEsperaPeloSinal = TimeSpan.FromSeconds(5);

    internal bool Causou(Exception excecao, CancellationToken tokenDoPedido) =>
        tokenDoPedido.IsCancellationRequested &&
        !aplicacao.ApplicationStopping.IsCancellationRequested &&
        (ParouComOSinal(excecao, tokenDoPedido) || InterrompeuOCorpo(excecao));

    // O servidor pode lançar a exceção do corpo incompleto antes de acionar o sinal do pedido. Sem tamanho declarado não se
    // espera: o corpo malformado de um cliente conectado falha do mesmo modo, e o sinal não viria.
    internal async Task AguardarSinalDoPedidoAsync(Exception excecao, HttpRequest requisicao, CancellationToken tokenDoPedido)
    {
        if (!tokenDoPedido.IsCancellationRequested && requisicao.ContentLength > 0 && InterrompeuOCorpo(excecao))
        {
            await Task.Delay(LimiteDaEsperaPeloSinal, relogio, tokenDoPedido)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static bool ParouComOSinal(Exception excecao, CancellationToken tokenDoPedido) =>
        excecao is OperationCanceledException cancelamento && cancelamento.CancellationToken == tokenDoPedido;

    private static bool InterrompeuOCorpo(Exception excecao) =>
        excecao is BadHttpRequestException { StatusCode: StatusCodes.Status400BadRequest };
}
