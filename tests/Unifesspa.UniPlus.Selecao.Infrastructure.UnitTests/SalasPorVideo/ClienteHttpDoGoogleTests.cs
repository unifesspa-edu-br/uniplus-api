namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.SalasPorVideo;

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

using AwesomeAssertions;

using Google.Protobuf;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;

using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;
using Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

public sealed class ClienteHttpDoGoogleTests
{
    private const string NomeDoCliente = "google-teste";
    private const string Segredo = "segredo-9f3";

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Chamada_ComResposta_ProtegeRastroENaoPropagaContexto(HttpStatusCode status)
    {
        using TcpListener servidor = IniciarServidor();
        using Captura captura = new(Endereco(servidor));
        using Activity operacao = IniciarOperacao();
        Task<string> atendimento = ResponderAsync(servidor, status);
        using HttpResponseMessage resposta = await EnviarAsync(captura.Cliente);
        string pedido = await atendimento;

        resposta.StatusCode.Should().Be(status);
        pedido.Should().Contain(Segredo).And.NotContain("traceparent:");
        ConferirRastro(captura, operacao, (int)status);
    }

    [Fact]
    public async Task Chamada_ForaDaAmostra_NaoPropagaContexto()
    {
        using TcpListener servidor = IniciarServidor();
        using Captura captura = new(Endereco(servidor));
        using Activity operacao = IniciarOperacao(ActivityTraceFlags.None);
        Task<string> atendimento = ResponderAsync(servidor, HttpStatusCode.OK);

        using HttpResponseMessage resposta = await EnviarAsync(captura.Cliente);

        (await atendimento).Should().Contain(Segredo).And.NotContain("traceparent:");
    }

    [Fact]
    public async Task Chamada_ComFalhaDeTransporte_ProtegeRastro()
    {
        using TcpListener servidor = IniciarServidor();
        Uri endereco = Endereco(servidor);
        servidor.Stop();
        using Captura captura = new(endereco);
        using Activity operacao = IniciarOperacao();
        Func<Task> enviar = async () => { using HttpResponseMessage resposta = await EnviarAsync(captura.Cliente); };

        await enviar.Should().ThrowAsync<HttpRequestException>();

        ConferirRastro(captura, operacao, null);
    }

    [Fact]
    public async Task Chamada_ComRedirecionamento_NaoSegueResposta()
    {
        using TcpListener servidor = IniciarServidor();
        using Captura captura = new(Endereco(servidor));
        Task<string> atendimento = ResponderAsync(servidor, HttpStatusCode.Redirect);

        using HttpResponseMessage resposta = await EnviarAsync(captura.Cliente);
        await atendimento;

        resposta.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    [Fact]
    public void Registro_ConfiguraTempoLimiteETamanhoDaResposta()
    {
        using Captura captura = new(new Uri("http://127.0.0.1/"));

        captura.Cliente.Timeout.Should().Be(TimeSpan.FromSeconds(10));
        captura.Cliente.MaxResponseContentBufferSize.Should().Be(256 * 1024);
    }

    private static TcpListener IniciarServidor()
    {
        TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        return servidor;
    }

    private static Uri Endereco(TcpListener servidor) =>
        new($"http://127.0.0.1:{((IPEndPoint)servidor.LocalEndpoint).Port}/");

    private static Activity IniciarOperacao(ActivityTraceFlags amostra = ActivityTraceFlags.Recorded) => new Activity("operacao.de.teste")
        .SetIdFormat(ActivityIdFormat.W3C)
        .SetParentId(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), amostra)
        .Start();

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"{Segredo}?valor={Segredo}", UriKind.Relative))
        {
            Content = new StringContent(Segredo),
        };
        return await cliente.SendAsync(pedido, CancellationToken.None);
    }

    private static async Task<string> ResponderAsync(TcpListener servidor, HttpStatusCode status)
    {
        using TcpClient conexao = await servidor.AcceptTcpClientAsync();
        await using NetworkStream fluxo = conexao.GetStream();
        using StreamReader leitor = new(fluxo, Encoding.ASCII, leaveOpen: true);
        string pedido = await LerPedidoAsync(leitor);
        byte[] resposta = Encoding.ASCII.GetBytes($"HTTP/1.1 {(int)status} resposta\r\nLocation: /outro\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        await fluxo.WriteAsync(resposta);
        return pedido;
    }

    private static async Task<string> LerPedidoAsync(StreamReader leitor)
    {
        StringBuilder pedido = new();
        string? linha;
        while (!string.IsNullOrEmpty(linha = await leitor.ReadLineAsync()))
            pedido.AppendLine(linha.ToLowerInvariant());
        char[] corpo = new char[Segredo.Length];
        int lidos = await leitor.ReadBlockAsync(corpo, 0, corpo.Length);
        pedido.Append(corpo, 0, lidos);
        return pedido.ToString();
    }

    private static void ConferirRastro(Captura captura, Activity operacao, int? codigo)
    {
        captura.Rastreador.ForceFlush(5000).Should().BeTrue();
        ByteString traceId = ByteString.CopyFrom(Convert.FromHexString(operacao.TraceId.ToHexString()));
        byte[][] corpos = [.. captura.Otlp.CorposDeRastro.Where(corpo =>
            SpanOtlp.LerExportacao(corpo).Any(span => span.TraceId.Equals(traceId)))];
        SpanOtlp span = corpos.SelectMany(SpanOtlp.LerExportacao).Should().ContainSingle().Which;
        span.Pai.Should().Equal(Convert.FromHexString(operacao.SpanId.ToHexString()));
        span.Resultado.CodigoHttp.Should().Be(codigo);
        string texto = Encoding.Latin1.GetString(corpos.Should().ContainSingle().Which);
        texto.Should().NotContain(Segredo).And.Contain("POST").And.Contain("127.0.0.1");
    }

    private sealed class Captura : IDisposable
    {
        private readonly ServiceProvider _servicos;

        public Captura(Uri endereco)
        {
            ServiceCollection servicos = new();
            servicos.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            servicos.AddSingleton<ConfiguracaoDoAcessoAoGoogle>();
            ClienteHttpDoGoogle.Registrar(servicos, NomeDoCliente, endereco);
            servicos.AddOpenTelemetry().WithTracing(tracing => tracing.AddHttpClientInstrumentation().AddOtlpExporter(ConfigurarExportacao));
            _servicos = servicos.BuildServiceProvider();
            Rastreador = _servicos.GetRequiredService<TracerProvider>();
            Cliente = _servicos.GetRequiredService<IHttpClientFactory>().CreateClient(NomeDoCliente);
        }

        public CapturaOtlpHttp Otlp { get; } = new();
        public TracerProvider Rastreador { get; }
        public HttpClient Cliente { get; }

        private void ConfigurarExportacao(OtlpExporterOptions opcoes)
        {
            opcoes.Protocol = OtlpExportProtocol.HttpProtobuf;
            opcoes.Compression = OtlpExportCompression.None;
            opcoes.ExportProcessorType = ExportProcessorType.Simple;
            opcoes.Endpoint = new Uri("http://otlp-ficticio.example/v1/traces");
            opcoes.HttpClientFactory = Otlp.CriarCliente;
        }

        public void Dispose()
        {
            Cliente.Dispose();
            _servicos.Dispose();
        }
    }
}
