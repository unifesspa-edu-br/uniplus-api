namespace Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using System.Collections.Immutable;
using System.Diagnostics;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Serilog.Context;

using Unifesspa.UniPlus.Infrastructure.Core.Logging;

/// <summary>Middleware de logging estruturado de requests HTTP.</summary>
/// <remarks>
/// Mascara valores de query string via <see cref="QueryStringMasker"/>, mas não segmentos
/// de path — PII em path segments vaza em camadas anteriores ao middleware (nginx, WAF, CDN,
/// cabeçalho Referer). Rotas devem usar identificadores opacos (UUID), nunca dados sensíveis
/// em path. Ver ADR-0019.
/// </remarks>
public sealed partial class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    private readonly QueryStringMasker _masker;
    private readonly CancelamentoPeloCliente _cancelamento;
    private readonly ImmutableArray<string> _prefixosSilenciados;

    public RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestLoggingMiddleware> logger,
        QueryStringMasker masker,
        IOptions<RequestLoggingOptions> options,
        CancelamentoPeloCliente cancelamento)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(masker);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(cancelamento);
        _next = next;
        _logger = logger;
        _masker = masker;
        _cancelamento = cancelamento;

        // ImmutableArray (não FrozenSet): a correspondência é por prefixo e fronteira, não por igualdade.
        _prefixosSilenciados = NormalizarPrefixos(options.Value.PrefixosSilenciados);
    }

    private static ImmutableArray<string> NormalizarPrefixos(IEnumerable<string> prefixos) =>
        prefixos
            .Select(NormalizarPrefixo)
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToImmutableArray();

    // A exceção que escapa do pipeline é registrada aqui; sem isso apareceria como Information 200, o status padrão.
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        long startTimestamp = Stopwatch.GetTimestamp();
        try
        {
            await ExecutarComMarcacaoDoCancelamentoAsync(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RegistrarResultado(context, startTimestamp, ex);
            throw;
        }

        RegistrarResultado(context, startTimestamp, null);
    }

    private async Task ExecutarComMarcacaoDoCancelamentoAsync(HttpContext context)
    {
        using IDisposable escopo = LogContext.Push(new MarcacaoDoErroDeCancelamento(_cancelamento, CancelamentoDoPedidoHttp.De(context).Token));
        await _next(context).ConfigureAwait(false);
    }

    private void RegistrarResultado(HttpContext context, long startTimestamp, Exception? falha)
    {
        double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        string method = context.Request.Method;
        string path = context.Request.Path.HasValue ? context.Request.Path.Value! : "/";
        string query = _masker.Mascarar(context.Request.QueryString);
        int statusCode = context.Response.StatusCode;
        if (falha is not null || statusCode >= 500)
        {
            LogRequestServerError(_logger, method, path, query, statusCode, elapsedMs, falha);
            return;
        }

        RegistrarResposta(context, method, path, query, statusCode, elapsedMs);
    }

    private void RegistrarResposta(HttpContext context, string method, string path, string query, int statusCode, double elapsedMs)
    {
        if (CancelamentoDoPedidoHttp.De(context).FoiDoCliente)
        {
            LogPedidoCancelado(_logger, method, path, query, statusCode, elapsedMs);
        }
        else if (statusCode >= 400)
        {
            LogRequestClientError(_logger, method, path, query, statusCode, elapsedMs);
        }
        else if (!DeveSilenciar(path))
        {
            LogRequestSucesso(_logger, method, path, query, statusCode, elapsedMs);
        }
    }

    // Span evita alocação no hot path em requests com trailing slash.
    private bool DeveSilenciar(string path)
    {
        ReadOnlySpan<char> pathSpan = path.AsSpan();
        if (pathSpan.Length > 1 && pathSpan[^1] == '/')
        {
            pathSpan = pathSpan.TrimEnd('/');
        }
        foreach (string prefixo in _prefixosSilenciados)
        {
            if (CorrespondeAoPrefixo(pathSpan, prefixo))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CorrespondeAoPrefixo(ReadOnlySpan<char> path, string prefixo) =>
        path.Equals(prefixo, StringComparison.OrdinalIgnoreCase) ||
        (path.Length > prefixo.Length &&
         path.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) &&
         path[prefixo.Length] == '/');

    private static string NormalizarPrefixo(string valor) =>
        valor.Length > 1 && valor.EndsWith('/') ? valor.TrimEnd('/') : valor;

    [LoggerMessage(Level = LogLevel.Information, Message = "HTTP {Method} {Path}{Query} cancelado pelo cliente, status {StatusCode}, em {ElapsedMs}ms")]
    private static partial void LogPedidoCancelado(ILogger logger, string method, string path, string query, int statusCode, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Information, Message = "HTTP {Method} {Path}{Query} respondeu {StatusCode} em {ElapsedMs}ms")]
    private static partial void LogRequestSucesso(ILogger logger, string method, string path, string query, int statusCode, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "HTTP {Method} {Path}{Query} respondeu {StatusCode} em {ElapsedMs}ms")]
    private static partial void LogRequestClientError(ILogger logger, string method, string path, string query, int statusCode, double elapsedMs);

    // Exception no último parâmetro: convenção do source generator do LoggerMessage —
    // vai para LogEvent.Exception (stack estruturada nos sinks), não para o template.
    [LoggerMessage(Level = LogLevel.Error, Message = "HTTP {Method} {Path}{Query} respondeu {StatusCode} em {ElapsedMs}ms")]
    private static partial void LogRequestServerError(ILogger logger, string method, string path, string query, int statusCode, double elapsedMs, Exception? ex);
}
