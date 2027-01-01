namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

internal static class ApoioDeRequestLogging
{
    internal static RequestLoggingMiddleware CriarMiddleware(RequestDelegate proximo) =>
        new(proximo, NullLogger<RequestLoggingMiddleware>.Instance, CriarMasker(), CriarOptions(), CriarClassificador());

    internal static RequestLoggingOptions CriarOpcoesSemPrefixos()
    {
        RequestLoggingOptions opcoes = new();
        opcoes.PrefixosSilenciados.Clear();
        return opcoes;
    }

    internal static async Task ExecutarAsync(DefaultHttpContext contexto, Logger logger, RequestDelegate proximo, RequestLoggingOptions? opcoes = null)
    {
        await using (logger)
        {
            using SerilogLoggerFactory fabrica = new(logger);
            RequestLoggingMiddleware middleware = new(proximo, fabrica.CreateLogger<RequestLoggingMiddleware>(),
                CriarMasker(opcoes), CriarOptions(opcoes), CriarClassificador());
            await middleware.InvokeAsync(contexto);
        }
    }

    internal static async Task<List<LogEvent>> ExecutarERetornarLogsAsync(
        string metodo, string caminho, int status, string? query = null, RequestLoggingOptions? opcoes = null)
    {
        DefaultHttpContext contexto = CriarContexto(metodo, caminho, query);
        (Logger logger, List<LogEvent> eventos) = CriarLoggerSerilog();
        await ExecutarAsync(contexto, logger, _ =>
        {
            contexto.Response.StatusCode = status;
            return Task.CompletedTask;
        }, opcoes);
        return eventos;
    }

    internal static DefaultHttpContext CriarContexto(string method, string path, string? query = null)
    {
        DefaultHttpContext context = new();
        context.Request.Method = method;
        context.Request.Path = path;
        if (!string.IsNullOrEmpty(query))
        {
            context.Request.QueryString = new QueryString(query);
        }

        return context;
    }

    internal static CancelamentoPeloCliente CriarClassificador(TimeProvider? relogio = null) =>
        new(NSubstitute.Substitute.For<Microsoft.Extensions.Hosting.IHostApplicationLifetime>(), relogio ?? TimeProvider.System);

    internal static QueryStringMasker CriarMasker(RequestLoggingOptions? opcoes = null) =>
        new(Options.Create(opcoes ?? new RequestLoggingOptions()));

    internal static IOptions<RequestLoggingOptions> CriarOptions(RequestLoggingOptions? opcoes = null) =>
        Options.Create(opcoes ?? new RequestLoggingOptions());

    internal static (Logger Logger, List<LogEvent> Eventos) CriarLoggerSerilog()
    {
        List<LogEvent> eventos = new();
        CapturingSink sink = new(eventos);
        Logger logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.Sink(sink)
            .CreateLogger();
        return (logger, eventos);
    }

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly List<LogEvent> _eventos;

        public CapturingSink(List<LogEvent> eventos)
        {
            _eventos = eventos;
        }

        public void Emit(LogEvent logEvent)
        {
            ArgumentNullException.ThrowIfNull(logEvent);
            _eventos.Add(logEvent);
        }
    }
}
