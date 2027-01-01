namespace Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using System.Diagnostics.CodeAnalysis;

using Errors;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IProblemTypeUriFactory _problemTypeUriFactory;
    private readonly IDomainErrorMapper _domainErrorMapper;
    private readonly CancelamentoPeloCliente _cancelamento;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IProblemTypeUriFactory problemTypeUriFactory,
        IDomainErrorMapper domainErrorMapper,
        CancelamentoPeloCliente cancelamento)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(problemTypeUriFactory);
        ArgumentNullException.ThrowIfNull(domainErrorMapper);
        ArgumentNullException.ThrowIfNull(cancelamento);
        _next = next;
        _logger = logger;
        _problemTypeUriFactory = problemTypeUriFactory;
        _domainErrorMapper = domainErrorMapper;
        _cancelamento = cancelamento;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Global exception boundary: unhandled exceptions must be converted to RFC 9457 ProblemDetails before bubbling out of the pipeline.")]
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CancelamentoDoPedidoHttp pedido = CancelamentoDoPedidoHttp.De(context);
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await TratarExcecaoAsync(context, ex, pedido).ConfigureAwait(false);
        }
    }

    private async Task TratarExcecaoAsync(HttpContext context, Exception ex, CancelamentoDoPedidoHttp pedido)
    {
        await _cancelamento.AguardarSinalDoPedidoAsync(ex, context.Request, pedido.Token).ConfigureAwait(false);
        if (_cancelamento.Causou(ex, pedido.Token))
        {
            EncerrarComoCanceladoPeloCliente(context.Response, pedido);
            return;
        }

        TraducaoDeExcecao traducao = TraducoesDeExcecao.Da(ex);
        traducao.Registrar(_logger, context.Request.Path, ex);
        await traducao.Escrever(context, ex, _problemTypeUriFactory, _domainErrorMapper).ConfigureAwait(false);
    }

    private static void EncerrarComoCanceladoPeloCliente(HttpResponse resposta, CancelamentoDoPedidoHttp pedido)
    {
        pedido.RegistrarComoDoCliente();
        if (!resposta.HasStarted)
        {
            resposta.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
    }
}
