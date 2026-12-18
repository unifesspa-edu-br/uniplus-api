namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;
using Wolverine.Runtime;

public sealed class FalhaDaConversaoDoPedidoAntigoTests
{
    [Fact]
    public async Task ConcluirFalha_ComMensagem_RegistraIdentificadorDoPedido()
    {
        using MetricasDaFilaDeEmail metricas = new(TimeProvider.System);
        ILogger<ConversaoDoPedidoAntigoDeEmail> logger = CriarLogger();
        using ServiceProvider servicos = CriarServicos(metricas, logger);
        IWolverineRuntime runtime = Substitute.For<IWolverineRuntime>();
        runtime.Services.Returns(servicos);
        IEnvelopeLifecycle ciclo = Substitute.For<IEnvelopeLifecycle>();
        Guid id = Guid.NewGuid();
        ciclo.Envelope.Returns(new Envelope { Id = Guid.NewGuid(), Message = new PedidoDeEmailDoFormatoAntigo(id, "", "", "", "", "") });
        await ConversaoDoPedidoAntigoDeEmail.ConcluirFalha(runtime, ciclo, "ConversaoEsgotada");
        ConferirLog(logger, id);
    }

    [Fact]
    public async Task ConcluirFalha_ComFalha_ConcluiRegistraMetricaEIdentificador()
    {
        using MetricasDaFilaDeEmail metricas = new(TimeProvider.System);
        long falhas = 0;
        using MeterListener leitor = CriarLeitor(metricas, valor => falhas += valor);
        ILogger<ConversaoDoPedidoAntigoDeEmail> logger = CriarLogger();
        using ServiceProvider servicos = CriarServicos(metricas, logger);
        IWolverineRuntime runtime = Substitute.For<IWolverineRuntime>();
        runtime.Services.Returns(servicos);
        IEnvelopeLifecycle ciclo = Substitute.For<IEnvelopeLifecycle>();
        Guid id = Guid.NewGuid();
        ciclo.Envelope.Returns(new Envelope { Id = id });
        await ConversaoDoPedidoAntigoDeEmail.ConcluirFalha(runtime, ciclo, "ConversaoEsgotada");
        await ciclo.Received(1).CompleteAsync();
        falhas.Should().Be(1);
        ConferirLog(logger, id);
    }

    private static ILogger<ConversaoDoPedidoAntigoDeEmail> CriarLogger()
    {
        ILogger<ConversaoDoPedidoAntigoDeEmail> logger = Substitute.For<ILogger<ConversaoDoPedidoAntigoDeEmail>>();
        logger.IsEnabled(LogLevel.Warning).Returns(true);
        return logger;
    }

    private static ServiceProvider CriarServicos(MetricasDaFilaDeEmail metricas, ILogger<ConversaoDoPedidoAntigoDeEmail> logger) =>
        new ServiceCollection().AddSingleton(metricas).AddSingleton(TimeProvider.System).AddSingleton(logger).BuildServiceProvider();

    private static void ConferirLog(ILogger<ConversaoDoPedidoAntigoDeEmail> logger, Guid id) =>
        logger.Received(1).Log(LogLevel.Warning, Arg.Any<EventId>(), Arg.Is<object>(s => s.ToString() == $"Conversão de e-mail falhou: mensagem {id}, categoria ConversaoEsgotada"), null, Arg.Any<Func<object, Exception?, string>>());

    private static MeterListener CriarLeitor(MetricasDaFilaDeEmail metricas, Action<long> registrar)
    {
        MeterListener leitor = new();
        leitor.InstrumentPublished = (instrumento, listener) =>
        {
            if (instrumento.Meter == metricas.Medidor && instrumento.Name == "uniplus.email.falhas") listener.EnableMeasurementEvents(instrumento);
        };
        leitor.SetMeasurementEventCallback<long>((_, valor, _, _) => registrar(valor));
        leitor.Start();
        return leitor;
    }
}
