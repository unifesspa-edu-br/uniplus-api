namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OpenTelemetry.Metrics;

using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Logging;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O servidor de verdade (Kestrel, não em memória), como o Host o monta: registro do pedido
/// e tratamento de exceção, com o mapeamento de erros do kernel. O cliente fala HTTP na ponta da
/// linha para fingir o envio interrompido e o corpo malformado.</summary>
public sealed class CorpoInterrompidoNoKestrelTests
{
    private const string Caminho = "/corpo";
    private const string Instrumento = "http.server.request.duration";

    [Fact]
    public async Task CorpoMalformadoDeClienteConectado_ContinuaRecusadoComoHoje()
    {
        ColetorDeRegistros registros = new();
        await using WebApplication servidor = await CriarServidorAsync(registros);
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        using ClienteDeHttpCru cliente = await ClienteDeHttpCru.ConectarAsync(new Uri(servidor.Urls.Single()));
        await cliente.EnviarAsync($"POST {Caminho} HTTP/1.1\r\nHost: 127.0.0.1\r\nTransfer-Encoding: chunked\r\n\r\nzz\r\n");
        string resposta = await cliente.LerRespostaAsync(prazo.Token);
        resposta.Should().StartWith("HTTP/1.1 500");
        resposta.Should().Contain("Ocorreu um erro inesperado");
    }

    [Fact(DisplayName = "Envio interrompido pelo cliente sai como cancelamento na métrica e não registra erro")]
    public async Task CorpoComTamanhoDeclaradoInterrompidoPeloCliente_RegistraCancelamentoSemErro()
    {
        const int abandonos = 50;
        ColetorDeRegistros registros = new();
        await using WebApplication servidor = await CriarServidorAsync(registros);
        using ColetorDeMedidas medidas = CriarColetor(servidor.Services);
        for (int i = 0; i < abandonos; i++)
        {
            await AbandonarEnvioAsync(servidor);
        }
        await ConferirMetricaAsync(medidas, abandonos);
        ConferirRegistros(registros, abandonos);
    }

    private static async Task<WebApplication> CriarServidorAsync(ColetorDeRegistros registros)
    {
        WebApplicationBuilder construtor = WebApplication.CreateSlimBuilder();
        construtor.WebHost.UseUrls("http://127.0.0.1:0");
        construtor.Configuration["ProblemType:BaseUri"] = MiddlewareDeErrosDeTeste.BaseUriDoCatalogo;
        RegistrarServicos(construtor.Services, construtor.Configuration, registros);
        WebApplication servidor = construtor.Build();
        MapDaLeituraDoCorpo(servidor);
        await servidor.StartAsync();
        return servidor;
    }

    private static void RegistrarServicos(IServiceCollection servicos, IConfiguration configuracao, ColetorDeRegistros registros)
    {
        servicos.AddSingleton<ILoggerFactory>(CriarFabricaDeLog(registros));
        servicos.AddRequestLogging();
        servicos.AddDomainErrorMapper(configuracao);
        servicos.AddSingleton(TimeProvider.System);
        servicos.AddOpenTelemetry().WithMetrics(metricas => metricas.AddAspNetCoreInstrumentation());
    }

    private static void MapDaLeituraDoCorpo(WebApplication servidor)
    {
        servidor.Map(Caminho, async (HttpContext contexto) =>
        {
            await contexto.Request.Body.CopyToAsync(Stream.Null, CancellationToken.None);
        });
        servidor.UseMiddleware<RequestLoggingMiddleware>();
        servidor.UseMiddleware<GlobalExceptionMiddleware>();
    }

    private static async Task AbandonarEnvioAsync(WebApplication servidor)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        using ClienteDeHttpCru cliente = await ClienteDeHttpCru.ConectarAsync(new Uri(servidor.Urls.Single()));
        await cliente.EnviarAsync($"POST {Caminho} HTTP/1.1\r\nHost: 127.0.0.1\r\nContent-Length: 1000\r\nExpect: 100-continue\r\n\r\n");
        string confirmacao = await cliente.LerAteLinhaEmBrancoAsync(prazo.Token);
        confirmacao.Should().StartWith("HTTP/1.1 100 Continue");
        await cliente.EnviarAsync(new string('x', 100));
        cliente.Fechar();
    }

    private static ColetorDeMedidas CriarColetor(IServiceProvider servicos)
    {
        IMeterFactory fabrica = servicos.GetRequiredService<IMeterFactory>();
        return new ColetorDeMedidas(fabrica.Create(new MeterOptions("Microsoft.AspNetCore.Hosting")));
    }

    private static async Task ConferirMetricaAsync(ColetorDeMedidas medidas, int esperadas)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        while (medidas.Registradas(Instrumento).Count < esperadas && !prazo.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10));
        }
        IReadOnlyList<MedidaColhida> registradas = medidas.Registradas(Instrumento);
        registradas.Count.Should().Be(esperadas);
        registradas.Should().OnlyContain(medida =>
            Equals(medida.Etiquetas.GetValueOrDefault("http.response.status_code"), 499));
    }

    private static void ConferirRegistros(ColetorDeRegistros registros, int esperados)
    {
        LogEvent[] cancelados = registros.Eventos.Where(e => e.Level == LogEventLevel.Information
            && e.MessageTemplate.Text.Contains("cancelado pelo cliente", StringComparison.Ordinal)).ToArray();
        cancelados.Length.Should().Be(esperados);
        registros.Eventos.Should().OnlyContain(e => e.Level < LogEventLevel.Error);
    }

    private static SerilogLoggerFactory CriarFabricaDeLog(ColetorDeRegistros registros)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [OpenTelemetryConfiguration.EnabledConfigurationKey] = "false" }).Build();
        Logger logger = new LoggerConfiguration().ConfigurarSerilog(configuracao).WriteTo.Sink(registros).CreateLogger();
        return new SerilogLoggerFactory(logger, dispose: true);
    }

    private sealed class ColetorDeRegistros : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Eventos { get; } = new();

        public void Emit(LogEvent logEvent) => Eventos.Enqueue(logEvent);
    }
}
