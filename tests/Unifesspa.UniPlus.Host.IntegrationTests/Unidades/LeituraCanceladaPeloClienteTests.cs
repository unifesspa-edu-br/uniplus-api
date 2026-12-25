namespace Unifesspa.UniPlus.Host.IntegrationTests.Unidades;

using System.Diagnostics;
using System.Diagnostics.Metrics;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Perfis;
using Unifesspa.UniPlus.Infrastructure.Core.Logging;
using Unifesspa.UniPlus.Infrastructure.Core.Messaging.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Monolito.Persistencia;

[Collection(MonolitoHostCollection.Name)]
public sealed class LeituraCanceladaPeloClienteTests(MonolitoPostgresFixture fixture)
{
    private const string Caminho = "/api/organizacao/unidades";
    private const string Instrumento = "http.server.request.duration";

    [Theory(DisplayName = "Leitura cancelada pelo cliente não registra erros")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ListarUnidades_ClienteCancelaDuranteLeitura_RegistraCancelamentoSemErros(bool kestrel)
    {
        string rastro = ActivityTraceId.CreateRandom().ToString();
        RegistrosDaLeituraCancelada registros = new();
        string controle = ActivityTraceId.CreateRandom().ToString();
        await VerificarAsync(registros, rastro, controle, kestrel);
    }

    private async Task VerificarAsync(RegistrosDaLeituraCancelada registros, string rastro, string controle, bool kestrel)
    {
        FimDaLeituraCancelada fim = new(rastro);
        ComandoDaLeituraCancelada comando = new();
        await using WebApplicationFactory<HostAssemblyMarker> fabrica = CriarFabrica(registros, fim, comando);
        if (kestrel)
        {
            fabrica.UseKestrel(0);
        }
        using HttpClient cliente = fabrica.CreateClient();
        await ConferirConsultaDeControleAsync(cliente, registros, controle);
        using ColetorDeMedidas medidas = CriarColetor(fabrica.Services);
        await ExecutarLeituraCanceladaAsync(fabrica.Services, cliente, fim, comando, registros, rastro);
        await ConferirMedidasAsync(medidas, registros, rastro);
        ConferirRegistros(registros, rastro);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarFabrica(
        RegistrosDaLeituraCancelada registros, FimDaLeituraCancelada fim, ComandoDaLeituraCancelada comando) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(CriarLogger(registros)));
            services.AcrescentarAoConjuntoDeRegistros(ServiceDescriptor.Singleton<Microsoft.AspNetCore.Hosting.IStartupFilter>(fim));
            services.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(comando));
        }));

    private static SerilogLoggerFactory CriarLogger(RegistrosDaLeituraCancelada registros)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [OpenTelemetryConfiguration.EnabledConfigurationKey] = "false" }).Build();
        Serilog.Core.Logger logger = new Serilog.LoggerConfiguration().ConfigurarSerilog(configuracao)
            .WriteTo.Sink(registros).CreateLogger();
        return new SerilogLoggerFactory(logger, dispose: true);
    }

    private static async Task ConferirConsultaDeControleAsync(HttpClient cliente, RegistrosDaLeituraCancelada registros, string rastro)
    {
        using HttpRequestMessage pedido = CriarPedido(rastro);
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido, prazo.Token);
        LogEvent[] eventos = registros.DoRastro(rastro);
        string detalhes = RegistrosDaLeituraCancelada.Descrever(eventos);
        Assert.True(resposta.StatusCode == System.Net.HttpStatusCode.OK, $"Esperado status 200; observado {resposta.StatusCode}.\n{detalhes}");
        LogEvent[] mensagens = eventos.Where(e => Equals(RegistrosDaLeituraCancelada.Valor(e, "SourceContext"),
            typeof(WolverineLoggingMiddlewareLogger).FullName) && e.Level == LogEventLevel.Information).ToArray();
        Assert.True(mensagens.Count(e => RegistrosDaLeituraCancelada.Valor(e, "RequestName") is not null) >= 2, $"Esperados pelo menos dois registros com RequestName.\n{detalhes}");
        Assert.True(mensagens.Any(e => RegistrosDaLeituraCancelada.Valor(e, "ElapsedMs") is not null), $"Esperado registro com ElapsedMs.\n{detalhes}");
        Assert.True(mensagens.Any(e => RegistrosDaLeituraCancelada.Valor(e, "ElapsedMs") is null), $"Esperado registro sem ElapsedMs.\n{detalhes}");
    }

    private static HttpRequestMessage CriarPedido(string rastro)
    {
        HttpRequestMessage pedido = new(HttpMethod.Get, Caminho);
        pedido.Headers.TryAddWithoutValidation("traceparent", $"00-{rastro}-{ActivitySpanId.CreateRandom()}-01");
        return pedido;
    }

    private static ColetorDeMedidas CriarColetor(IServiceProvider servicos)
    {
        IMeterFactory fabrica = servicos.GetRequiredService<IMeterFactory>();
        return new ColetorDeMedidas(fabrica.Create(new MeterOptions("Microsoft.AspNetCore.Hosting")));
    }

    private static async Task ExecutarLeituraCanceladaAsync(IServiceProvider servicos, HttpClient cliente, FimDaLeituraCancelada fim,
        ComandoDaLeituraCancelada comando, RegistrosDaLeituraCancelada registros, string rastro)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        await using TransacaoRetidaDeTeste transacao = await TransacaoRetidaDeTeste.AbrirAsync(servicos, prazo.Token);
        UniPlusDbContext contexto = transacao.Servicos.GetRequiredService<UniPlusDbContext>();
        await contexto.Database.ExecuteSqlRawAsync("LOCK TABLE organizacao.unidades IN ACCESS EXCLUSIVE MODE", prazo.Token);
        await CancelarAsync(cliente, transacao, fim, comando, registros, rastro);
    }

    private static async Task CancelarAsync(HttpClient cliente, TransacaoRetidaDeTeste bloqueador, FimDaLeituraCancelada fim,
        ComandoDaLeituraCancelada comando, RegistrosDaLeituraCancelada registros, string rastro)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        using CancellationTokenSource cancelamento = new();
        using HttpRequestMessage requisicao = CriarPedido(rastro);
        Task<HttpResponseMessage> pedido = cliente.SendAsync(requisicao, cancelamento.Token);
        await EsperarECancelarAsync(bloqueador, cancelamento);
        await ConferirCancelamentoAsync(pedido, fim, comando, registros, rastro, prazo.Token);
    }

    private static async Task EsperarECancelarAsync(TransacaoRetidaDeTeste bloqueador, CancellationTokenSource cancelamento)
    {
        try
        {
            await bloqueador.AguardarBloqueioAsync();
        }
        finally
        {
            await cancelamento.CancelAsync();
        }
    }

    private static async Task ConferirCancelamentoAsync(Task<HttpResponseMessage> pedido, FimDaLeituraCancelada fim,
        ComandoDaLeituraCancelada comando, RegistrosDaLeituraCancelada registros, string rastro, CancellationToken prazo)
    {
        Exception? excecao = await Record.ExceptionAsync(() => pedido.WaitAsync(prazo));
        Assert.True(excecao is OperationCanceledException, $"Esperado cancelamento do cliente; observado {excecao?.GetType().Name ?? "nenhuma exceção"}.\n{Detalhes(registros, rastro)}");
        await EsperarAsync(comando.Cancelado.Task, "O comando não foi cancelado no prazo", registros, rastro, prazo);
        await EsperarAsync(fim.Concluido.Task, "O pedido não terminou no prazo", registros, rastro, prazo);
        (bool abortado, int status, long corpo) = await fim.Concluido.Task;
        Assert.True(abortado, $"Esperado RequestAborted sinalizado.\n{Detalhes(registros, rastro)}");
        Assert.True(status == 499, $"Esperado status 499 no servidor; observado {status}.\n{Detalhes(registros, rastro)}");
        Assert.True(corpo == 0, $"Esperado corpo vazio; observado tamanho {corpo}.\n{Detalhes(registros, rastro)}");
    }

    private static async Task EsperarAsync(Task tarefa, string mensagem,
        RegistrosDaLeituraCancelada registros, string rastro, CancellationToken prazo)
    {
        Task concluida = await Task.WhenAny(tarefa, Task.Delay(Timeout.InfiniteTimeSpan, prazo));
        Assert.True(concluida == tarefa, $"{mensagem}.\n{Detalhes(registros, rastro)}");
        await tarefa;
    }

    private static string Detalhes(RegistrosDaLeituraCancelada registros, string rastro) =>
        RegistrosDaLeituraCancelada.Descrever(registros.DoRastro(rastro));

    private static async Task ConferirMedidasAsync(ColetorDeMedidas medidas, RegistrosDaLeituraCancelada registros, string rastro)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        while (medidas.Registradas(Instrumento).Count == 0 && !prazo.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10));
        }
        IReadOnlyList<MedidaColhida> registradas = medidas.Registradas(Instrumento);
        Assert.True(registradas.Count == 1, $"Esperada uma métrica no prazo; observadas {registradas.Count}.\n{Detalhes(registros, rastro)}");
        MedidaColhida medida = Assert.Single(registradas);
        Assert.True(medida.Etiquetas.TryGetValue("http.response.status_code", out object? status) && Equals(status, 499),
            $"Esperada métrica com status 499; observado {status}.\n{Detalhes(registros, rastro)}");
    }

    private static void ConferirRegistros(RegistrosDaLeituraCancelada registros, string rastro)
    {
        LogEvent[] eventos = registros.DoRastro(rastro);
        string detalhes = RegistrosDaLeituraCancelada.Descrever(eventos);
        LogEvent[] pedidos = eventos.Where(e => Equals(RegistrosDaLeituraCancelada.Valor(e, "Path"), Caminho)
            && Equals(RegistrosDaLeituraCancelada.Valor(e, "StatusCode"), 499) && e.Level == LogEventLevel.Information
            && e.MessageTemplate.Text.Contains("cancelado pelo cliente", StringComparison.Ordinal)).ToArray();
        Assert.True(pedidos.Length == 1, $"Esperado um registro informativo do pedido com status 499; observados {pedidos.Length}.\n{detalhes}");
        Assert.True(eventos.All(e => e.Level < LogEventLevel.Error), $"Não eram esperados registros de erro.\n{detalhes}");
    }
}
