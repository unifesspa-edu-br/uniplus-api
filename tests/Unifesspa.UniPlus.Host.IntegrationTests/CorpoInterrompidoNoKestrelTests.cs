namespace Unifesspa.UniPlus.Host.IntegrationTests;

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Unidades;
using Unifesspa.UniPlus.Infrastructure.Core.Logging;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O envio que o cliente interrompe no meio do corpo não é erro do sistema (ADR-0189): na rota real,
/// com o tamanho declarado e a conexão fechada antes de o corpo chegar, o pedido termina como
/// cancelamento pelo cliente — 499 na métrica, um registro informativo e nenhum erro nem trecho do
/// corpo nos registros. O JSON malformado de um cliente conectado continua recusado como hoje.
/// </summary>
[Collection(MonolitoHostCollection.Name)]
public sealed class CorpoInterrompidoNoKestrelTests(MonolitoPostgresFixture fixture)
{
    private const string Rota = "/api/configuracao/admin/campi";
    private const string Leandro = "leandro.viana";
    private const string Instrumento = "http.server.request.duration";
    private const string TrechoDoCorpo = "trecho-ficticio-do-corpo-enviado";
    private const string CodigoMalformado = "uniplus.requisicao.malformada";

    [Fact(DisplayName = "O corpo interrompido pelo cliente na rota real sai como cancelamento, sem erro nem corpo nos registros")]
    public async Task CorpoInterrompidoNaRotaReal_RegistraCancelamentoSemErro()
    {
        await ConcederPermissaoDaRotaAsync();
        string rastro = ActivityTraceId.CreateRandom().ToString();
        RegistrosDaLeituraCancelada registros = new();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = CriarServidor(registros);
        servidor.UseKestrel(0);
        using HttpClient cliente = servidor.CreateClient();
        Uri endereco = cliente.BaseAddress!;
        using ColetorDeMedidas medidas = CriarColetor(servidor.Services);
        await InterromperEnvioAsync(endereco, rastro);
        await ConferirMetricaAsync(medidas, registros, rastro);
        ConferirRegistros(registros, rastro);
    }

    [Fact(DisplayName = "O JSON malformado de um cliente conectado na rota real continua recusado como hoje, sem repetir o corpo")]
    public async Task JsonMalformadoNaRotaReal_ContinuaRecusadoSemRepetirOCorpo()
    {
        await ConcederPermissaoDaRotaAsync();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = CriarServidor(new());
        servidor.UseKestrel(0);
        using HttpClient cliente = servidor.CreateClient();
        using HttpRequestMessage pedido = CriarPedidoMalformado();
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(CodigoMalformado);
        corpo.Should().NotContain(TrechoDoCorpo);
    }

    private Task<Guid> ConcederPermissaoDaRotaAsync() =>
        ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Leandro, PermissaoConfiguracao.CampiManter.Codigo);

    private WebApplicationFactory<HostAssemblyMarker> CriarServidor(RegistrosDaLeituraCancelada registros) =>
        new MonolitoApiFactory(fixture.ConnectionString, wolverineEnabled: false).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(CriarLogger(registros)))));

    private static SerilogLoggerFactory CriarLogger(RegistrosDaLeituraCancelada registros)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [OpenTelemetryConfiguration.EnabledConfigurationKey] = "false" }).Build();
        Serilog.Core.Logger logger = new Serilog.LoggerConfiguration().ConfigurarSerilog(configuracao)
            .WriteTo.Sink(registros).CreateLogger();
        return new SerilogLoggerFactory(logger, dispose: true);
    }

    private static ColetorDeMedidas CriarColetor(IServiceProvider servicos)
    {
        IMeterFactory fabrica = servicos.GetRequiredService<IMeterFactory>();
        return new ColetorDeMedidas(fabrica.Create(new MeterOptions("Microsoft.AspNetCore.Hosting")));
    }

    private static async Task InterromperEnvioAsync(Uri endereco, string rastro)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        using ClienteDeHttpCru cru = await ClienteDeHttpCru.ConectarAsync(endereco);
        await cru.EnviarAsync(CabecalhosDoEnvio(rastro));
        string confirmacao = await cru.LerAteLinhaEmBrancoAsync(prazo.Token);
        confirmacao.Should().StartWith("HTTP/1.1 100 Continue");
        await cru.EnviarAsync($"{{\"nome\":\"{TrechoDoCorpo}\"}}");
        cru.Fechar();
    }

    private static string CabecalhosDoEnvio(string rastro) =>
        $"POST {Rota} HTTP/1.1\r\n"
        + "Host: 127.0.0.1\r\n"
        + "Content-Length: 1000\r\n"
        + "Expect: 100-continue\r\n"
        + $"Authorization: {TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}\r\n"
        + $"{TestAuthHandler.UserIdHeader}: {Leandro}\r\n"
        + $"Idempotency-Key: {Guid.NewGuid()}\r\n"
        + $"traceparent: 00-{rastro}-{ActivitySpanId.CreateRandom()}-01\r\n"
        + "\r\n";

    private static HttpRequestMessage CriarPedidoMalformado()
    {
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(Rota, UriKind.Relative));
        pedido.Content = new StringContent($"{{\"nome\":\"{TrechoDoCorpo}\"", Encoding.UTF8, "application/json");
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Leandro);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return pedido;
    }

    private static async Task ConferirMetricaAsync(ColetorDeMedidas medidas, RegistrosDaLeituraCancelada registros, string rastro)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        while (medidas.Registradas(Instrumento).Count == 0 && !prazo.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10));
        }
        IReadOnlyList<MedidaColhida> registradas = medidas.Registradas(Instrumento);
        Assert.True(registradas.Count == 1, $"Esperada uma métrica no prazo; observadas {registradas.Count}.\n{DetalhesDosRegistros(registros, rastro)}");
        MedidaColhida medida = Assert.Single(registradas);
        Assert.True(medida.Etiquetas.TryGetValue("http.response.status_code", out object? status) && Equals(status, 499),
            $"Esperada métrica com status 499; observado {status}.\n{DetalhesDosRegistros(registros, rastro)}");
    }

    private static void ConferirRegistros(RegistrosDaLeituraCancelada registros, string rastro)
    {
        LogEvent[] eventos = registros.DoRastro(rastro);
        string detalhes = RegistrosDaLeituraCancelada.Descrever(eventos);
        LogEvent[] cancelados = eventos.Where(e => Equals(RegistrosDaLeituraCancelada.Valor(e, "Path"), Rota)
            && Equals(RegistrosDaLeituraCancelada.Valor(e, "StatusCode"), 499) && e.Level == LogEventLevel.Information
            && e.MessageTemplate.Text.Contains("cancelado pelo cliente", StringComparison.Ordinal)).ToArray();
        Assert.True(cancelados.Length == 1, $"Esperado um registro informativo do cancelamento; observados {cancelados.Length}.\n{detalhes}");
        Assert.True(eventos.All(e => e.Level < LogEventLevel.Error), $"Não eram esperados registros de erro.\n{detalhes}");
        Assert.True(eventos.All(e => !ContemTrechoDoCorpo(e)), $"Nenhum registro deveria conter o trecho do corpo enviado.\n{detalhes}");
    }

    private static string DetalhesDosRegistros(RegistrosDaLeituraCancelada registros, string rastro) =>
        RegistrosDaLeituraCancelada.Descrever(registros.DoRastro(rastro));

    private static bool ContemTrechoDoCorpo(LogEvent evento) =>
        evento.MessageTemplate.Text.Contains(TrechoDoCorpo, StringComparison.Ordinal)
        || evento.Properties.Values.OfType<ScalarValue>().Any(valor => valor.Value is string texto
            && texto.Contains(TrechoDoCorpo, StringComparison.Ordinal));
}
