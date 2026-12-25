namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

public sealed class ClienteHttpDoAcessoAoGoogleTests
{
    [Fact]
    public async Task ChamadasBemSucedidas_NaoGeramRegistroComEnderecoNemToken()
    {
        using CenarioDoAcessoAoGoogle cenario = new();

        await cenario.ObterTokenAsync();

        cenario.Registros.Todos.Should().BeEmpty();
    }

    [Fact]
    public async Task RegistroDoClienteNoNivelMaisDetalhado_NaoMostraCredencial()
    {
        using CenarioDoAcessoAoGoogle cenario = new() { RegistroDoClienteLigado = true };

        await cenario.ObterTokenAsync();

        cenario.Google.Chamadas.Should().HaveCount(3);
        cenario.Registros.Todos.Should().Contain(registro => registro.Nivel == LogLevel.Trace);
        cenario.Registros.Texto.Should().NotContainAny(
            CenarioDoAcessoAoGoogle.TokenDoPod, GoogleFalso.TokenFederado, GoogleFalso.PedidoAssinado, GoogleFalso.TokenDeAcesso);
    }

    [Fact]
    public async Task CabecalhoDeAutorizacao_JaNaRequisicao_SaiOcultoNoRegistro()
    {
        using CenarioDoAcessoAoGoogle cenario = new() { RegistroDoClienteLigado = true };
        using HttpClient cliente = cenario.Provedores.GetRequiredService<IHttpClientFactory>()
            .CreateClient(ChamadaAoGoogle.NomeDoClienteHttp);
        using HttpRequestMessage requisicao = new(HttpMethod.Post, new Uri($"https://{GoogleFalso.Assinatura}/"))
        {
            Content = new StringContent("{}"),
        };
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GoogleFalso.TokenFederado);

        using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, CancellationToken.None);

        cenario.Registros.Texto.Should().Contain("Authorization").And.NotContain(GoogleFalso.TokenFederado);
    }

    [Fact]
    public async Task Credencial_NaoFicaNaRequisicaoDepoisDoEnvio()
    {
        using GoogleFalso google = new();
        using HttpMessageInvoker chamada = new(new AutorizacaoNoEnvio(google), disposeHandler: false);
        using HttpRequestMessage requisicao = new(HttpMethod.Post, new Uri($"https://{GoogleFalso.Assinatura}/"))
        {
            Content = new StringContent("{}"),
        };
        requisicao.Options.Set(AutorizacaoNoEnvio.TokenDoPortador, GoogleFalso.TokenFederado);

        using HttpResponseMessage resposta = await chamada.SendAsync(requisicao, CancellationToken.None);

        google.Chamadas.Should().ContainSingle().Which.Autorizacao.Should().Be($"Bearer {GoogleFalso.TokenFederado}");
        requisicao.ToString().Should().NotContain(GoogleFalso.TokenFederado);
    }

    [Fact]
    public void Cliente_TemTempoLimiteETamanhoMaximoDaResposta()
    {
        using ServiceProvider servicos = Montar();

        using HttpClient cliente = servicos.GetRequiredService<IHttpClientFactory>()
            .CreateClient(ChamadaAoGoogle.NomeDoClienteHttp);

        cliente.Timeout.Should().Be(TimeSpan.FromSeconds(10));
        cliente.MaxResponseContentBufferSize.Should().Be(64 * 1024);
    }

    [Fact]
    public void Cliente_NaoSegueRedirecionamento()
    {
        using ServiceProvider servicos = Montar();

        HttpMessageHandler manipulador = Manipulador(servicos);
        while (manipulador is DelegatingHandler intermediario)
        {
            manipulador = intermediario.InnerHandler!;
        }

        manipulador.Should().BeOfType<SocketsHttpHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public void Cliente_UsaOProxyDaConfiguracaoDoGoogle()
    {
        using ServiceProvider servicos = Montar(usarProxy: true);
        HttpMessageHandler manipulador = Manipulador(servicos);
        while (manipulador is DelegatingHandler intermediario)
        {
            manipulador = intermediario.InnerHandler!;
        }

        SocketsHttpHandler sockets = manipulador.Should().BeOfType<SocketsHttpHandler>().Which;
        sockets.UseProxy.Should().BeTrue();
        sockets.Proxy.Should().BeOfType<WebProxy>().Which.Address.Should().Be(new Uri(EnderecoDoProxy));
    }

    [Fact]
    public async Task Chamada_NaoGeraAtividadeDeRastreamento()
    {
        using ServiceProvider servicos = Montar();
        using HttpMessageInvoker chamada = new(Manipulador(servicos), disposeHandler: false);
        using SocketsHttpHandler comum = new();
        using HttpMessageInvoker chamadaComum = new(comum, disposeHandler: false);

        (await ContarAtividadesAsync(chamadaComum)).Should().Be(1);
        (await ContarAtividadesAsync(chamada)).Should().Be(0);
    }

    [Fact]
    public async Task Chamada_ComAtividadeAtual_NaoEnviaCabecalhosDeRastreamento()
    {
        using ServiceProvider servicos = Montar();
        using HttpMessageInvoker chamada = new(Manipulador(servicos), disposeHandler: false);
        using SocketsHttpHandler comum = new();
        using HttpMessageInvoker chamadaComum = new(comum, disposeHandler: false);
        ConcurrentQueue<Activity> atividades = [];
        using ActivityListener ouvinte = Ouvir(atividades);
        using Activity atividade = new Activity("acesso-de-teste").SetIdFormat(ActivityIdFormat.W3C).Start();
        atividade.TraceStateString = "teste=valor";
        atividade.AddBaggage("teste", "valor");

        (await LerPedidoAsync(chamadaComum)).Should().Contain("traceparent:");
        string pedido = await LerPedidoAsync(chamada);
        pedido.Should().NotContain("traceparent:").And.NotContain("tracestate:").And.NotContain("baggage:");
    }

    private const string EnderecoDoProxy = "http://proxy-ficticio.example:3128";

    private static ServiceProvider Montar(bool usarProxy = false) => new ServiceCollection()
        .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            [new("GoogleWorkspace:ProxyUrl", usarProxy ? EnderecoDoProxy : null)]).Build())
        .AddAcessoAoGoogle()
        .BuildServiceProvider();

    private static HttpMessageHandler Manipulador(ServiceProvider servicos) =>
        servicos.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ChamadaAoGoogle.NomeDoClienteHttp);

    // Um servidor local de uma resposta só, para a chamada passar pela pilha de rede de verdade.
    private static async Task<int> ContarAtividadesAsync(HttpMessageInvoker chamada)
    {
        using TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        int porta = ((IPEndPoint)servidor.LocalEndpoint).Port;
        ConcurrentQueue<Activity> atividades = [];
        using ActivityListener ouvinte = Ouvir(atividades);

        await ChamarAsync(chamada, servidor, porta);

        return atividades.Count(atividade => atividade.GetTagItem("server.port") as int? == porta);
    }

    private static async Task ChamarAsync(HttpMessageInvoker chamada, TcpListener servidor, int porta)
    {
        Task<string> atendimento = ResponderAsync(servidor);
        using HttpRequestMessage requisicao = new(HttpMethod.Get, new Uri($"http://127.0.0.1:{porta}/"));
        using HttpResponseMessage resposta = await chamada.SendAsync(requisicao, CancellationToken.None);
        await atendimento;
    }

    private static async Task<string> LerPedidoAsync(HttpMessageInvoker chamada)
    {
        using TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        int porta = ((IPEndPoint)servidor.LocalEndpoint).Port;
        Task<string> atendimento = ResponderAsync(servidor);
        using HttpRequestMessage requisicao = new(HttpMethod.Get, new Uri($"http://127.0.0.1:{porta}/"));
        using HttpResponseMessage resposta = await chamada.SendAsync(requisicao, CancellationToken.None);
        return await atendimento;
    }

    private static ActivityListener Ouvir(ConcurrentQueue<Activity> atividades)
    {
        ActivityListener ouvinte = new()
        {
            ShouldListenTo = static origem => origem.Name == "System.Net.Http",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = atividades.Enqueue,
        };
        ActivitySource.AddActivityListener(ouvinte);

        return ouvinte;
    }

    private static async Task<string> ResponderAsync(TcpListener servidor)
    {
        using TcpClient conexao = await servidor.AcceptTcpClientAsync();
        await using NetworkStream fluxo = conexao.GetStream();
        using StreamReader leitor = new(fluxo, Encoding.ASCII, leaveOpen: true);
        StringBuilder pedido = new();
        string? linha;
        while (!string.IsNullOrEmpty(linha = await leitor.ReadLineAsync()))
        {
            pedido.AppendLine(linha);
        }

        await fluxo.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray());
        return pedido.ToString().ToLowerInvariant();
    }
}
