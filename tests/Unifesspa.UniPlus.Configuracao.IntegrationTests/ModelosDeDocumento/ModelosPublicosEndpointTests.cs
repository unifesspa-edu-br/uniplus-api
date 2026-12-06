namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModelosPublicosEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Rota = "/api/configuracao/modelos-documento";
    private const string Midia = "application/vnd.uniplus.modelo-documento.v1+json";

    [Fact]
    public async Task Listar_Anonimo_RetornaListaESeloQuePermiteRevalidacao()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage primeira = CriarRequisicao(Midia);
        using HttpResponseMessage resposta = await client.SendAsync(primeira);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoCache.Should().BeTrue();
        resposta.Headers.ETag.Should().NotBeNull();
        using HttpRequestMessage segunda = CriarRequisicao(Midia);
        segunda.Headers.IfNoneMatch.Add(resposta.Headers.ETag!);
        using HttpResponseMessage revalidacao = await client.SendAsync(segunda);
        revalidacao.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Listar_AnonimoComVersaoDesconhecida_Retorna406()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarRequisicao("application/vnd.uniplus.modelo-documento.v9+json");
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    private static HttpRequestMessage CriarRequisicao(string midia)
    {
        HttpRequestMessage request = new(HttpMethod.Get, new Uri(Rota, UriKind.Relative));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(midia));
        return request;
    }
}
