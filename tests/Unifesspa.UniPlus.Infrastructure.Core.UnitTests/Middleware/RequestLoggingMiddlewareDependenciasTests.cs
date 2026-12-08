namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware.ApoioDeRequestLogging;

public class RequestLoggingMiddlewareDependenciasTests
{
    [Fact]
    public async Task InvokeAsync_DentroDoEscopoDeLogContext_DeveEnriquecerComCorrelationId()
    {
        // O middleware de correlação cria o escopo que enriquece o registro da requisição.
        const string correlationId = "req-logging-test-id";
        DefaultHttpContext context = CriarContexto("GET", "/api/x");
        (Logger logger, List<LogEvent> eventos) = CriarLoggerSerilog();

        using (LogContext.PushProperty(CorrelationIdMiddleware.LogContextProperty, correlationId))
            await ExecutarAsync(context, logger, _ => Task.CompletedTask);

        LogEvent log = eventos.Should().ContainSingle().Subject;
        log.Properties.Should().ContainKey(CorrelationIdMiddleware.LogContextProperty);
        log.Properties[CorrelationIdMiddleware.LogContextProperty]
            .ToString().Trim('"').Should().Be(correlationId);
    }

    [Fact]
    public void Construtor_ComDependenciaNula_DeveLancarArgumentNullException()
    {
        Func<RequestLoggingMiddleware> semNext =
            () => new RequestLoggingMiddleware(null!, NullLogger<RequestLoggingMiddleware>.Instance, CriarMasker(), CriarOptions(), CriarClassificador());
        Func<RequestLoggingMiddleware> semLogger =
            () => new RequestLoggingMiddleware(_ => Task.CompletedTask, null!, CriarMasker(), CriarOptions(), CriarClassificador());
        Func<RequestLoggingMiddleware> semMasker =
            () => new RequestLoggingMiddleware(_ => Task.CompletedTask, NullLogger<RequestLoggingMiddleware>.Instance, null!, CriarOptions(), CriarClassificador());
        Func<RequestLoggingMiddleware> semOptions =
            () => new RequestLoggingMiddleware(_ => Task.CompletedTask, NullLogger<RequestLoggingMiddleware>.Instance, CriarMasker(), null!, CriarClassificador());

        semNext.Should().Throw<ArgumentNullException>();
        semLogger.Should().Throw<ArgumentNullException>();
        semMasker.Should().Throw<ArgumentNullException>();
        semOptions.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Construtor_CancelamentoNulo_LancaArgumentNullException()
    {
        Func<RequestLoggingMiddleware> semCancelamento =
            () => new RequestLoggingMiddleware(_ => Task.CompletedTask, NullLogger<RequestLoggingMiddleware>.Instance, CriarMasker(), CriarOptions(), null!);
        semCancelamento.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task InvokeAsync_ComContextoNulo_DeveLancarArgumentNullException()
    {
        RequestLoggingMiddleware middleware = new(
            _ => Task.CompletedTask,
            NullLogger<RequestLoggingMiddleware>.Instance,
            CriarMasker(),
            CriarOptions(), CriarClassificador());

        Func<Task> acao = () => middleware.InvokeAsync(null!);

        await acao.Should().ThrowAsync<ArgumentNullException>();
    }

}
