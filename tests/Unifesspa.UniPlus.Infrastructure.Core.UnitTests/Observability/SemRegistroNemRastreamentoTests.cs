namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Observability;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using OpenTelemetry.Instrumentation.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

/// <summary>O cliente HTTP protegido, ao lado de um comum no mesmo contêiner, com a rede simulada.</summary>
public sealed class SemRegistroNemRastreamentoTests : IDisposable
{
    private const string Protegido = "protegido";
    private const string Comum = "comum";

    private static readonly Uri Endereco = new("https://servico.exemplo/consulta");

    private readonly ColetorDeRegistros _registros = new();
    private readonly RedeQueGuardaARequisicao _rede = new();
    private readonly ServiceProvider _servicos;

    public SemRegistroNemRastreamentoTests()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging(construtor => construtor.SetMinimumLevel(LogLevel.Trace).AddProvider(_registros));
        servicos.AddHttpClient(Protegido).ConfigurePrimaryHttpMessageHandler(() => _rede).SemRegistroNemRastreamento();
        servicos.AddHttpClient(Comum).ConfigurePrimaryHttpMessageHandler(() => _rede);
        _servicos = servicos.BuildServiceProvider();
    }

    public void Dispose()
    {
        _servicos.Dispose();
        _rede.Dispose();
        _registros.Dispose();
    }

    [Theory(DisplayName = "Só a chamada do cliente protegido fica fora do rastreamento")]
    [InlineData(Protegido, false)]
    [InlineData(Comum, true)]
    public async Task EnviarAsync_FiltroDoRastreamento_IgnoraSoOClienteProtegido(string cliente, bool rastreada)
    {
        using HttpResponseMessage resposta = await Cliente(cliente).GetAsync(Endereco);

        Filtro()(_rede.UltimaRequisicao!).Should().Be(rastreada);
    }

    [Fact(DisplayName = "O envio síncrono do cliente protegido também fica fora do rastreamento")]
    public void Enviar_ClienteProtegido_FicaForaDoRastreamento()
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Get, Endereco);

        using HttpResponseMessage resposta = Cliente(Protegido).Send(requisicao);

        Filtro()(_rede.UltimaRequisicao!).Should().BeFalse();
    }

    [Theory(DisplayName = "Só a chamada do cliente protegido não gera registro de execução")]
    [InlineData(Protegido, false)]
    [InlineData(Comum, true)]
    public async Task EnviarAsync_RegistroDeExecucao_CalaSoOClienteProtegido(string cliente, bool registrada)
    {
        using HttpResponseMessage resposta = await Cliente(cliente).GetAsync(Endereco);

        _registros.Linhas.Any(linha => linha.Contains(Endereco.Host, StringComparison.Ordinal)).Should().Be(registrada);
    }

    private HttpClient Cliente(string nome) => _servicos.GetRequiredService<IHttpClientFactory>().CreateClient(nome);

    private Func<HttpRequestMessage, bool> Filtro() =>
        _servicos.GetRequiredService<IOptions<HttpClientTraceInstrumentationOptions>>().Value.FilterHttpRequestMessage!;

    private sealed class RedeQueGuardaARequisicao : HttpMessageHandler
    {
        public HttpRequestMessage? UltimaRequisicao { get; private set; }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            UltimaRequisicao = request;
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));
    }
}
