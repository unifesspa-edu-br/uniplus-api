namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Observability;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using OpenTelemetry;
using OpenTelemetry.Instrumentation.Http;
using OpenTelemetry.Trace;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

public sealed class ComRastreamentoSemEnderecoTests : IDisposable
{
    private const string Segredo = "segredo-9f3";
    private const string Protegido = "protegido";
    private const string Comum = "comum";
    private readonly ConcurrentQueue<Activity> _atividades = new();
    private readonly ColetorDeRegistros _registros = new();
    private readonly ServiceProvider _servicos;
    private readonly TracerProvider _rastreador;
    private readonly SimpleActivityExportProcessor _processador;

    public ComRastreamentoSemEnderecoTests()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging(c => c.SetMinimumLevel(LogLevel.Trace).AddProvider(_registros));
        servicos.AddHttpClient(Protegido).ComRastreamentoSemEndereco();
        servicos.AddHttpClient("outro-protegido").ComRastreamentoSemEndereco();
        servicos.AddHttpClient(Comum);
        _processador = new SimpleActivityExportProcessor(new ExportadorEmMemoria(_atividades));
        servicos.AddOpenTelemetry().WithTracing(c => c.AddHttpClientInstrumentation().AddProcessor(_processador));
        _servicos = servicos.BuildServiceProvider();
        _rastreador = _servicos.GetRequiredService<TracerProvider>();
    }

    public void Dispose()
    {
        _rastreador.Dispose();
        _servicos.Dispose();
        _processador.Dispose();
        _registros.Dispose();
    }

    [Theory]
    [InlineData(200)]
    [InlineData(404)]
    [InlineData(503)]
    public async Task EnviarAsync_ComResposta_ProtegeEnderecoEPreservaResultado(int codigo)
    {
        using TcpListener servidor = IniciarServidor();
        Task atendimento = ResponderAsync(servidor, codigo);
        using HttpResponseMessage resposta = await EnviarAsync(Protegido, Endereco(servidor), CancellationToken.None);
        await atendimento;
        resposta.StatusCode.Should().Be((HttpStatusCode)codigo);
        Activity atividade = Atividade(servidor);
        ConferirProtecao(atividade);
        atividade.GetTagItem("http.response.status_code").Should().Be(codigo);
    }

    [Fact]
    public async Task EnviarAsync_ComFalhaDeTransporte_ProtegeEndereco()
    {
        using TcpListener servidor = IniciarServidor();
        Task atendimento = FecharConexaoAsync(servidor);
        Func<Task> envio = async () => await EnviarAsync(Protegido, Endereco(servidor), CancellationToken.None);
        await envio.Should().ThrowAsync<HttpRequestException>();
        await atendimento;
        ConferirProtecao(Atividade(servidor));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnviarAsync_ComInterrupcao_ProtegeEndereco(bool tempoEsgotado)
    {
        using TcpListener servidor = IniciarServidor();
        using CancellationTokenSource cancelar = new();
        using HttpClient cliente = Cliente(Protegido);
        if (tempoEsgotado)
            cliente.Timeout = TimeSpan.FromMilliseconds(500);
        Task atendimento = AguardarInterrupcaoAsync(servidor, cancelar, tempoEsgotado);
        Func<Task> envio = async () => await EnviarAsync(cliente, Endereco(servidor), cancelar.Token);
        await envio.Should().ThrowAsync<OperationCanceledException>();
        await atendimento;
        ConferirProtecao(Atividade(servidor));
    }

    [Fact]
    public async Task EnviarAsync_ClienteComum_PreservaEnderecoCompleto()
    {
        using TcpListener servidor = IniciarServidor();
        Task atendimento = ResponderAsync(servidor, 200);
        using HttpResponseMessage resposta = await EnviarAsync(Comum, Endereco(servidor), CancellationToken.None);
        await atendimento;
        Atividade(servidor).GetTagItem("url.full")!.ToString().Should().StartWith($"http://127.0.0.1:{Porta(servidor)}/{Segredo}");
    }

    [Fact]
    public void Configurar_ComDelegadosAnteriores_PreservaOrdemERegistraUmaVez()
    {
        ServiceCollection servicos = new();
        int chamadas = 0;
        servicos.Configure<HttpClientTraceInstrumentationOptions>(o => o.EnrichWithException = (a, e) =>
        {
            chamadas++;
            a.SetStatus(ActivityStatusCode.Error, e.Message);
        });
        servicos.AddHttpClient("um").ComRastreamentoSemEndereco();
        servicos.AddHttpClient("dois").ComRastreamentoSemEndereco();
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        HttpClientTraceInstrumentationOptions opcoes = provedor.GetRequiredService<IOptions<HttpClientTraceInstrumentationOptions>>().Value;
        using Activity atividade = new Activity("GET").Start();
        using HttpRequestMessage requisicao = new(HttpMethod.Get, "https://exemplo.test/segredo-9f3");
        RastroSemEndereco.Marcar(requisicao);
        opcoes.EnrichWithHttpRequestMessage!(atividade, requisicao);
        opcoes.EnrichWithException!(atividade, new HttpRequestException(Segredo));
        chamadas.Should().Be(1);
        atividade.StatusDescription.Should().BeNull();
    }

    private void ConferirProtecao(Activity atividade)
    {
        atividade.DisplayName.Should().NotContain(Segredo);
        (atividade.StatusDescription ?? "").Should().NotContain(Segredo);
        atividade.TagObjects.Select(static atributo => $"{atributo.Key}={atributo.Value}").Should()
            .NotContain(static atributo => atributo.Contains(Segredo, StringComparison.Ordinal));
        atividade.Events.SelectMany(static evento => evento.Tags).Select(static atributo => $"{atributo.Key}={atributo.Value}").Should()
            .NotContain(static atributo => atributo.Contains(Segredo, StringComparison.Ordinal));
        atividade.GetTagItem("http.request.method").Should().Be("POST");
        atividade.GetTagItem("server.address").Should().Be("127.0.0.1");
        atividade.GetTagItem("url.full")!.ToString().Should().StartWith("http://127.0.0.1:").And.NotContain(Segredo);
        _registros.Linhas.Should().NotContain(l => l.Contains(Segredo, StringComparison.Ordinal));
    }

    // A coleta vale para o processo inteiro: a porta separa as chamadas deste teste das de outros em paralelo.
    private Activity Atividade(TcpListener servidor) =>
        _atividades.Should().ContainSingle(atividade => Equals(atividade.GetTagItem("server.port"), Porta(servidor))).Subject;

    private static int Porta(TcpListener servidor) => ((IPEndPoint)servidor.LocalEndpoint).Port;

    private HttpClient Cliente(string nome) => _servicos.GetRequiredService<IHttpClientFactory>().CreateClient(nome);

    private async Task<HttpResponseMessage> EnviarAsync(string nome, Uri endereco, CancellationToken cancelamento)
    {
        using HttpClient cliente = Cliente(nome);
        return await EnviarAsync(cliente, endereco, cancelamento);
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, Uri endereco, CancellationToken cancelamento)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Post, endereco) { Content = new StringContent(Segredo) };
        return await cliente.SendAsync(requisicao, cancelamento);
    }

    private static TcpListener IniciarServidor()
    {
        TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        return servidor;
    }

    private static Uri Endereco(TcpListener servidor) => new($"http://127.0.0.1:{Porta(servidor)}/{Segredo}?valor={Segredo}");

    private static async Task ResponderAsync(TcpListener servidor, int codigo)
    {
        using TcpClient conexao = await servidor.AcceptTcpClientAsync();
        using NetworkStream fluxo = conexao.GetStream();
        await ReceberAsync(fluxo);
        byte[] resposta = Encoding.ASCII.GetBytes($"HTTP/1.1 {codigo} Resposta\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        await fluxo.WriteAsync(resposta);
    }

    private static async Task ReceberAsync(NetworkStream fluxo) =>
        (await fluxo.ReadAsync(new byte[4096])).Should().BePositive();

    private static async Task FecharConexaoAsync(TcpListener servidor)
    {
        using TcpClient conexao = await servidor.AcceptTcpClientAsync();
        using NetworkStream fluxo = conexao.GetStream();
        await ReceberAsync(fluxo);
    }

    private static async Task AguardarInterrupcaoAsync(TcpListener servidor, CancellationTokenSource cancelar, bool tempoEsgotado)
    {
        using TcpClient conexao = await servidor.AcceptTcpClientAsync();
        using NetworkStream fluxo = conexao.GetStream();
        await ReceberAsync(fluxo);
        if (!tempoEsgotado)
            cancelar.Cancel();
        while (await fluxo.ReadAsync(new byte[4096]) != 0) { }
    }

    private sealed class ExportadorEmMemoria(ConcurrentQueue<Activity> atividades) : BaseExporter<Activity>
    {
        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (Activity atividade in batch)
                atividades.Enqueue(atividade);
            return ExportResult.Success;
        }
    }
}
