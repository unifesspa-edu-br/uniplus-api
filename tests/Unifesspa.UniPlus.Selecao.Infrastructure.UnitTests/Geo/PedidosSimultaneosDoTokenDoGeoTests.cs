namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Geo;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que um pedido encontra quando chega no meio da gravação ou do descarte do token do Geo.</summary>
public sealed class PedidosSimultaneosDoTokenDoGeoTests : IDisposable
{
    private readonly RelogioComAcaoNaConsulta _relogio = new();
    private readonly KeycloakSimulado _keycloak = new();
    private readonly GeoTokenProvider _provedor;

    public PedidosSimultaneosDoTokenDoGeoTests()
    {
        IHttpClientFactory clientes = Substitute.For<IHttpClientFactory>();
        clientes.CreateClient(GeoTokenProvider.NomeDoClienteHttp).Returns(_ => new HttpClient(_keycloak, disposeHandler: false));
        GeoOptions opcoes = new()
        {
            BaseUrl = "https://geo.exemplo.test",
            OAuth = new GeoOAuthOptions
            {
                TokenEndpoint = "https://keycloak.exemplo.test/token",
                ClientId = "cliente-do-geo",
                ClientSecret = "segredo-do-geo",
            },
        };
        _provedor = new GeoTokenProvider(clientes, Options.Create(opcoes), NullLogger<GeoTokenProvider>.Instance, _relogio);
    }

    public void Dispose()
    {
        _provedor.Dispose();
        _keycloak.Dispose();
    }

    [Fact(DisplayName = "Pedido que chega enquanto o token novo é guardado espera por ele, sem ler token sem validade")]
    public async Task Obter_DuranteAGravacaoDoToken_AguardaEReaproveita()
    {
        Task<string>? simultaneo = null;
        // Recebida a resposta, a próxima consulta da hora é a que calcula a validade do token.
        _keycloak.AoResponder = () => _relogio.NaProximaConsulta(() => simultaneo = _provedor.ObterAsync(CancellationToken.None));

        string renovado = await _provedor.ObterAsync(CancellationToken.None);

        renovado.Should().Be("token-1");
        simultaneo.Should().NotBeNull();
        (await simultaneo!).Should().Be("token-1");
        _keycloak.Pedidos.Should().Be(1);
    }

    [Fact(DisplayName = "Descarte no meio da leitura não separa o token da validade, e o pedido seguinte renova")]
    public async Task Obter_DescarteDuranteALeitura_DevolveOTokenLidoEDepoisRenova()
    {
        string guardado = await _provedor.ObterAsync(CancellationToken.None);
        _relogio.NaProximaConsulta(() => _provedor.Descartar(guardado));

        (await _provedor.ObterAsync(CancellationToken.None)).Should().Be("token-1");
        (await _provedor.ObterAsync(CancellationToken.None)).Should().Be("token-2");
    }

    [Fact(DisplayName = "Descartar um token já substituído mantém o atual")]
    public async Task Descartar_TokenJaSubstituido_MantemOAtual()
    {
        string recusado = await _provedor.ObterAsync(CancellationToken.None);
        _provedor.Descartar(recusado);
        await _provedor.ObterAsync(CancellationToken.None);

        _provedor.Descartar(recusado);

        (await _provedor.ObterAsync(CancellationToken.None)).Should().Be("token-2");
        _keycloak.Pedidos.Should().Be(2);
    }

    private sealed class KeycloakSimulado : HttpMessageHandler
    {
        public int Pedidos { get; private set; }

        public Action? AoResponder { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Pedidos++;
            AoResponder?.Invoke();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{ "access_token": "token-{{Pedidos}}", "expires_in": 300 }"""),
            });
        }
    }
}
