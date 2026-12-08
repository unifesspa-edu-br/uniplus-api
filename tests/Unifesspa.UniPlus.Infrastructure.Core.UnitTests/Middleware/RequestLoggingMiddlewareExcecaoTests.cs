namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware.ApoioDeRequestLogging;

public class RequestLoggingMiddlewareExcecaoTests
{
    [Fact]
    public async Task InvokeAsync_QuandoProximoLancaExcecao_DeveLogarNivelErrorComExceptionEPropagar()
    {
        // Cenário defensivo: GlobalExceptionMiddleware normalmente absorve
        // exceções e seta status 5xx. Se por algum motivo a exception
        // escapar (bug no pipeline, middleware removido), o request-logger
        // precisa sinalizar a falha — não pode aparecer como Information 200.
        DefaultHttpContext context = CriarContexto("GET", "/api/x");
        (Logger logger, List<LogEvent> eventos) = CriarLoggerSerilog();
        InvalidOperationException falhaSimulada = new("falha simulada");

        Func<Task> acao = () => ExecutarAsync(context, logger, _ => throw falhaSimulada);
        await acao.Should().ThrowAsync<InvalidOperationException>().Where(ex => ReferenceEquals(ex, falhaSimulada));

        LogEvent log = eventos.Should().ContainSingle().Subject;
        log.Level.Should().Be(LogEventLevel.Error);
        log.Exception.Should().BeSameAs(falhaSimulada);
    }

    [Fact]
    public async Task InvokeAsync_QuandoProximoLancaExcecaoEmPathSilenciado_DeveAindaLogar()
    {
        // Silenciamento aplica-se apenas a requests bem-sucedidos. Falha
        // (exception) em /health não pode desaparecer — é exatamente quando
        // o oncall precisa enxergar.
        DefaultHttpContext context = CriarContexto("GET", "/health");
        (Logger logger, List<LogEvent> eventos) = CriarLoggerSerilog();

        await FluentActions.Invoking(() => ExecutarAsync(context, logger, _ => throw new InvalidOperationException("dependência indisponível")))
            .Should().ThrowAsync<InvalidOperationException>();

        eventos.Should().ContainSingle();
        eventos[0].Level.Should().Be(LogEventLevel.Error);
    }

}
