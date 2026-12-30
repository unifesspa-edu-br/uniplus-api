namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed class LeituraIsoladaDosPrazosTests
{
    [Fact]
    public async Task ListarAsync_FalhaNaLeitura_ContaFalhaEPermiteNovaTentativa()
    {
        using ServiceProvider servicos = new ServiceCollection().BuildServiceProvider();
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using Coleta coleta = new(metricas);
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        Guid processo = Guid.NewGuid();
        (await leitura.ListarAsync(processo, DateTimeOffset.UtcNow, 10, CancellationToken.None)).Should().BeEmpty();
        (await leitura.ListarAsync(processo, DateTimeOffset.UtcNow, 10, CancellationToken.None)).Should().BeEmpty();
        coleta.Falhas.Should().Be(2);
        coleta.Processo.Should().Be(processo.ToString());
    }

    [Fact]
    public async Task ListarAsync_Cancelamento_InterrompeSemContarFalha()
    {
        using ServiceProvider servicos = new ServiceCollection().BuildServiceProvider();
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using Coleta coleta = new(metricas);
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        using CancellationTokenSource cancelamento = new();
        cancelamento.Cancel();
        Func<Task> acao = () => leitura.ListarAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, 10, cancelamento.Token);
        await acao.Should().ThrowAsync<OperationCanceledException>();
        coleta.Falhas.Should().Be(0);
    }

    [Fact]
    public async Task ListarAsync_CanceladoDuranteLeitura_PropagaSemRegistrarFalha()
    {
        using CancellationTokenSource cancelamento = new();
        using ServiceProvider servicos = new ServiceCollection().AddScoped<PrazosAEncerrarDoProcesso>(_ =>
        {
            cancelamento.Cancel();
            throw new OperationCanceledException(cancelamento.Token);
        }).BuildServiceProvider();
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using Coleta coleta = new(metricas);
        ILogger<LeituraIsoladaDosPrazos> logger = CriarLogger();
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, logger);
        Func<Task> acao = () => leitura.ListarAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, 10, cancelamento.Token);
        await acao.Should().ThrowAsync<OperationCanceledException>();
        coleta.Falhas.Should().Be(0);
        logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, "OperationCanceledException")]
    [InlineData(1, "TimeoutException")]
    [InlineData(2, "InvalidOperationException")]
    public async Task ListarAsync_FalhaComTokenAtivo_RegistraMotivoSeguroEContinua(int tipo, string motivo)
    {
        using ServiceProvider servicos = ServicosComFalha(tipo);
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using Coleta coleta = new(metricas);
        ILogger<LeituraIsoladaDosPrazos> logger = CriarLogger();
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, logger);
        Guid processo = Guid.NewGuid();
        (await leitura.ListarAsync(processo, DateTimeOffset.UtcNow, 10, CancellationToken.None)).Should().BeEmpty();
        coleta.Falhas.Should().Be(1);
        string registro = logger.ReceivedCalls().Single(c => c.GetMethodInfo().Name == nameof(ILogger.Log)).GetArguments()[2]!.ToString()!;
        registro.Should().Contain(processo.ToString()).And.Contain(motivo).And.NotContain("mensagem privada da dependência");
        if (tipo == 2) registro.Should().Contain(nameof(FormatException)).And.NotContain("mensagem interna privada");
    }

    private static ServiceProvider ServicosComFalha(int tipo) =>
        new ServiceCollection().AddScoped<PrazosAEncerrarDoProcesso>(_ => throw tipo switch
        {
            0 => new OperationCanceledException("mensagem privada da dependência"),
            1 => new TimeoutException("mensagem privada da dependência"),
            _ => new InvalidOperationException("mensagem privada da dependência", new FormatException("mensagem interna privada")),
        }).BuildServiceProvider();

    [Fact]
    public async Task ListarConvocacoesAsync_FalhaNaLeitura_IdentificaRotinaEProcesso()
    {
        using ServiceProvider servicos = new ServiceCollection().BuildServiceProvider();
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using Coleta coleta = new(metricas);
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        Guid processo = Guid.NewGuid();
        (await leitura.ListarConvocacoesAsync(processo, DateTimeOffset.UtcNow, 10, CancellationToken.None)).Should().BeEmpty();
        coleta.Falhas.Should().Be(1);
        coleta.Processo.Should().Be(processo.ToString());
        coleta.Rotina.Should().Be("convocacoes");
    }

    [Fact]
    public async Task ListarConvocacoesAsync_Cancelamento_InterrompeSemContarFalha()
    {
        using ServiceProvider servicos = new ServiceCollection().BuildServiceProvider();
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using Coleta coleta = new(metricas);
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        using CancellationTokenSource cancelamento = new();
        cancelamento.Cancel();
        Func<Task> acao = () => leitura.ListarConvocacoesAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, 10, cancelamento.Token);
        await acao.Should().ThrowAsync<OperationCanceledException>();
        coleta.Falhas.Should().Be(0);
    }

    private static ILogger<LeituraIsoladaDosPrazos> CriarLogger()
    {
        ILogger<LeituraIsoladaDosPrazos> logger = Substitute.For<ILogger<LeituraIsoladaDosPrazos>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        return logger;
    }

    private sealed class Coleta : IDisposable
    {
        private readonly MeterListener _listener = new();
        public long Falhas { get; private set; }
        public string? Processo { get; private set; }
        public string? Rotina { get; private set; }

        public Coleta(MetricasDasFalhasDeLeituraDosPrazos metricas)
        {
            _listener.InstrumentPublished = (instrumento, leitor) => { if (instrumento.Meter == metricas.Medidor) leitor.EnableMeasurementEvents(instrumento); };
            _listener.SetMeasurementEventCallback<long>((_, valor, marcas, _) => { Falhas += valor; Processo = marcas[0].Value?.ToString(); Rotina = marcas[1].Value?.ToString(); });
            _listener.Start();
        }

        public void Dispose() => _listener.Dispose();
    }
}
