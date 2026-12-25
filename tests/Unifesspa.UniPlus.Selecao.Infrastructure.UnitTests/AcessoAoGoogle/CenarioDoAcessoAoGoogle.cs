namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Diagnostics;
using System.Net;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

/// <summary>O registro de produção do acesso ao Google, com o Google falso no lugar da rede.</summary>
internal sealed class CenarioDoAcessoAoGoogle : IDisposable
{
    public const string ContaOrganizadora = "organizadora@universidade-ficticia.example";
    public const string ContaDeServico = "salas@projeto-ficticio.iam.gserviceaccount.example";
    public const string Provedor = "projects/000000000000/locations/global/workloadIdentityPools/grupo-ficticio/providers/provedor-ficticio";
    public const string TokenDoPod = "token-do-pod-ficticio";
    public const string Escopo = "https://escopo.example/agenda";

    private ServiceProvider? _provedor;

    public CenarioDoAcessoAoGoogle()
    {
        ArquivoDoToken = Path.Join(Path.GetTempPath(), $"token-do-pod-{Guid.NewGuid():N}");
        File.WriteAllText(ArquivoDoToken, $"{TokenDoPod}\n");
        Configuracao = ConfiguracaoCompleta(ArquivoDoToken);
    }

    public string ArquivoDoToken { get; }

    public Dictionary<string, string?> Configuracao { get; }

    public GoogleFalso Google { get; } = new();

    public RegistrosColetados Registros { get; } = new();

    /// <summary>Volta a ligar o registro que o cliente HTTP faz sozinho, desligado na produção.</summary>
    public bool RegistroDoClienteLigado { get; init; }

    public BaseProcessor<Activity>? ProcessadorDeRastros { get; init; }

    public FakeTimeProvider Relogio { get; } = new(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));

    public ServiceProvider Provedores => _provedor ??= Montar();

    public Task<Result<string>> ObterTokenAsync(params string[] escopos) =>
        Provedores.GetRequiredService<IAcessoAoGoogle>().ObterTokenDeAcessoAsync(
            escopos.Length == 0 ? [Escopo] : escopos, CancellationToken.None);

    public async Task SubirAsync()
    {
        foreach (IHostedService servico in Provedores.GetServices<IHostedService>())
        {
            await servico.StartAsync(CancellationToken.None);
        }
    }

    public void Dispose()
    {
        _provedor?.Dispose();
        Google.Dispose();
        Registros.Dispose();
        File.Delete(ArquivoDoToken);
    }

    private static Dictionary<string, string?> ConfiguracaoCompleta(string arquivoDoToken) => new()
    {
        ["GoogleWorkspace:Enabled"] = "true",
        ["GoogleWorkspace:OrganizerEmail"] = ContaOrganizadora,
        ["GoogleWorkspace:ServiceAccountEmail"] = ContaDeServico,
        ["GoogleWorkspace:Audience"] = $"https://iam.googleapis.com/{Provedor}",
        ["GoogleWorkspace:TokenFile"] = arquivoDoToken,
        ["GoogleWorkspace:ProxyUrl"] = "http://proxy-ficticio.example:3128",
    };

    // Só a rede é falsa: o resto do envio é o de produção.
    private void TrocarARedeDoCliente(ServiceCollection servicos)
    {
        IHttpClientBuilder cliente = servicos.AddHttpClient(ChamadaAoGoogle.NomeDoClienteHttp)
            .ConfigurePrimaryHttpMessageHandler((manipulador, _) => ((DelegatingHandler)manipulador).InnerHandler = Google);
        if (RegistroDoClienteLigado)
        {
            cliente.AddDefaultLogger();
        }
    }

    // Assim como o host em desenvolvimento, valida as dependências ao montar o provedor.
    private ServiceProvider Montar()
    {
        ServiceCollection servicos = new();
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(Configuracao).Build();
        servicos.AddSingleton(configuracao);
        servicos.AddLogging(registro => registro.SetMinimumLevel(LogLevel.Trace).AddProvider(Registros));
        servicos.AddSingleton<TimeProvider>(Relogio);
        if (ProcessadorDeRastros is not null)
        {
            RegistrarObservabilidade(servicos, configuracao, ProcessadorDeRastros);
        }

        servicos.AddAcessoAoGoogle();
        TrocarARedeDoCliente(servicos);

        return servicos.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static void RegistrarObservabilidade(
        IServiceCollection servicos, IConfiguration configuracao, BaseProcessor<Activity> processador)
    {
        IHostEnvironment ambiente = Substitute.For<IHostEnvironment>();
        ambiente.EnvironmentName.Returns(Environments.Development);
        servicos.AdicionarObservabilidade("uniplus", configuracao, ambiente);
        servicos.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(processador));
        servicos.Configure<OtlpExporterOptions>(static opcoes =>
        {
            opcoes.Protocol = OtlpExportProtocol.HttpProtobuf;
            opcoes.HttpClientFactory = static () => new HttpClient(new TransporteOtlpDeTeste());
        });
    }

    // O pipeline central mantém seu exportador OTLP, mas os testes não dependem de um Collector.
    private sealed class TransporteOtlpDeTeste : HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            new(HttpStatusCode.OK);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));
    }
}
