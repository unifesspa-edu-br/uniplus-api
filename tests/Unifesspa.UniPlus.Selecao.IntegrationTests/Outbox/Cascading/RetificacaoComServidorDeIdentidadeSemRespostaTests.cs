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
public sealed class RetificacaoComServidorDeIdentidadeSemRespostaTests(CascadingFixture fixture)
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

    [Fact(DisplayName = "Retificar com assinantes novos e o servidor de identidade sem responder devolve 503 e mantém a versão vigente")]
    public async Task Retificar_ServidorDeIdentidadeSemResponder_Responde503SemGravar()
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_ServidorDeIdentidadeSemResponder_Responde503SemGravar));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = HostSemServidorDeIdentidade())
        using (HttpClient cliente = host.CreateClient())
        {
            (JsonObject antes, string etagAntes) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);

            using HttpResponseMessage resposta = await RetificarComAssinanteNovoAsync(cliente, processo, documento, antes);

            resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
            await ConferirVersaoVigenteIntactaAsync(cliente, processo, antes, etagAntes);
        }
    }

    private static async Task<HttpResponseMessage> RetificarComAssinanteNovoAsync(HttpClient cliente, Guid processo, Guid documento, JsonObject antes)
    {
        JsonObject proposta = (JsonObject)antes.DeepClone();
        Fase(proposta)["assinantes"] = new JsonArray("conta-ficticia-a");
        return await EnviarComAConfiguracaoAsync(cliente, processo, documento, proposta);
    }

    private static async Task ConferirVersaoVigenteIntactaAsync(HttpClient cliente, Guid processo, JsonObject antes, string etagAntes)
    {
        (JsonObject depois, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        etagDepois.Should().Be(etagAntes);
        depois.ToJsonString().Should().Be(antes.ToJsonString());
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
