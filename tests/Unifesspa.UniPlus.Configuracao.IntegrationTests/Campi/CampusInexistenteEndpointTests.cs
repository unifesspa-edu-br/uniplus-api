namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Campi;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class CampusInexistenteEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Fact]
    public async Task Atualizar_InexistenteESiglaVazia_RetornaAsDuasRecusas()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao();
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement erros = problema.RootElement.GetProperty("errors");
        erros.GetArrayLength().Should().Be(2);
        erros[0].GetProperty("field").GetString().Should().Be("sigla");
        erros[0].GetProperty("code").GetString().Should().Be("uniplus.configuracao.campus.sigla_obrigatoria");
        erros[1].TryGetProperty("field", out _).Should().BeFalse();
        erros[1].GetProperty("code").GetString().Should().Be("uniplus.configuracao.campus.nao_encontrado");
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.campus.sigla_obrigatoria");
    }

    private static HttpRequestMessage Requisicao()
    {
        Guid id = Guid.CreateVersion7();
        HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/campi/{id}", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(new { id, sigla = "", nome = "Campus", cidadeCodigoIbge = "1504208", cidadeNome = "Marabá", cidadeUf = "PA" });
        return request;
    }
}
