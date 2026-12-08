namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Logging;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;

using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

using Unifesspa.UniPlus.Infrastructure.Core.Logging;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

public sealed class MarcacaoDoErroDeCancelamentoTests
{
    [Theory]
    [MemberData(nameof(PedidoCanceladoPeloClienteNoMiddlewareTests.Casos), MemberType = typeof(PedidoCanceladoPeloClienteNoMiddlewareTests))]
    public void Registrar_CasosDeCancelamento_FiltraSomenteErroDoCliente(string caso, int status)
    {
        using CenarioDeCancelamento cenario = new(caso);
        Coletor coletor = new();
        using Logger logger = CriarLogger(coletor);
        using (LogContext.Push(new MarcacaoDoErroDeCancelamento(cenario.Classificador, cenario.Token)))
        {
            logger.Error(cenario.Excecao, "Registro de teste");
        }
        coletor.Eventos.Should().HaveCount(status == 499 ? 0 : 1);
        coletor.Eventos.Should().OnlyContain(evento => evento.Level == LogEventLevel.Error);
    }

    [Theory]
    [InlineData(LogEventLevel.Warning)]
    [InlineData(LogEventLevel.Fatal)]
    public void Registrar_CancelamentoEmOutroNivel_PreservaRegistro(LogEventLevel nivel)
    {
        using CenarioDeCancelamento cenario = new("pedido");
        Coletor coletor = new();
        using Logger logger = CriarLogger(coletor);
        using (LogContext.Push(new MarcacaoDoErroDeCancelamento(cenario.Classificador, cenario.Token)))
        {
            logger.Write(nivel, cenario.Excecao, "Registro de teste");
        }
        coletor.Eventos.Should().ContainSingle().Which.Level.Should().Be(nivel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData("true")]
    public void Registrar_MarcaNaoBooleanaVerdadeira_PreservaErro(object valor)
    {
        Coletor coletor = new();
        using Logger logger = CriarLogger(coletor);
        logger.ForContext(MarcacaoDoErroDeCancelamento.Propriedade, valor).Error("Falha de teste");
        coletor.Eventos.Should().ContainSingle().Which.Level.Should().Be(LogEventLevel.Error);
    }

    internal static Logger CriarLogger(Coletor coletor)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [OpenTelemetryConfiguration.EnabledConfigurationKey] = "false" }).Build();
        return new LoggerConfiguration().ConfigurarSerilog(configuracao).WriteTo.Sink(coletor).CreateLogger();
    }

    internal sealed class Coletor : ILogEventSink
    {
        public List<LogEvent> Eventos { get; } = [];

        public void Emit(LogEvent logEvent) => Eventos.Add(logEvent);
    }
}
