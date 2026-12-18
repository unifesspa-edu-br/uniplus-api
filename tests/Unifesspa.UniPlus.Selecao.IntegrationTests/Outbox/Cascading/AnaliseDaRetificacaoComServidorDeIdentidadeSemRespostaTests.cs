namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using NSubstitute;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AnaliseDaRetificacaoComServidorDeIdentidadeSemRespostaTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Analisar a retificação com assinantes novos e o servidor de identidade sem responder devolve 503")]
    public async Task Analisar_ServidorDeIdentidadeSemResponder_Responde503()
    {
        (HttpClient original, Guid processo, _) = await PublicadoAsync(fixture, nameof(Analisar_ServidorDeIdentidadeSemResponder_Responde503));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = HostSemServidorDeIdentidade())
        using (HttpClient cliente = host.CreateClient())
        {
            using HttpResponseMessage resposta = await AnalisarComAssinanteNovoAsync(cliente, processo);

            resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
            using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.auth.servidor_de_identidade.indisponivel");
        }
    }

    private static async Task<HttpResponseMessage> AnalisarComAssinanteNovoAsync(HttpClient cliente, Guid processo)
    {
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Fase(configuracao)["assinantes"] = new JsonArray("conta-ficticia-a");
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
        return await cliente.SendAsync(pedido);
    }

    private static JsonObject Fase(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(fase => fase!["chave"]!.GetValue<string>() == ProcessoComResultadosPreliminares.ChaveDaFase)!.AsObject();

    private WebApplicationFactory<HostAssemblyMarker> HostSemServidorDeIdentidade()
    {
        IConfigurationManager<OpenIdConnectConfiguration> semResposta = Substitute.For<IConfigurationManager<OpenIdConnectConfiguration>>();
        semResposta.GetConfigurationAsync(Arg.Any<CancellationToken>()).Returns<Task<OpenIdConnectConfiguration>>(
            _ => throw new InvalidOperationException("IDX20803: Unable to obtain configuration from 'http://identidade-interna/.well-known/openid-configuration'."));
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opcoes => opcoes.ConfigurationManager = semResposta)));
    }
}
