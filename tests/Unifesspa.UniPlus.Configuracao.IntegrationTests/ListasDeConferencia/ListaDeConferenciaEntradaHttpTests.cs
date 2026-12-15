namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ListaDeConferenciaEntradaHttpTests(ConfiguracaoEndpointFixture fixture)
{
    [Theory]
    [InlineData("{\"codigo\":\"LISTA\",\"nome\":\"Lista\",\"itens\":\"texto\"}", HttpStatusCode.BadRequest)]
    [InlineData("{\"codigo\":\"LISTA\",\"nome\":\"Lista\",\"itens\":[{\"chave\":\"a\",\"texto\":\"A\",\"condicoes\":{}}]}", HttpStatusCode.BadRequest)]
    [InlineData("{\"codigo\":\"LISTA\",\"nome\":\"Lista\",\"itens\":[{\"chave\":\"a\",\"texto\":\"A\",\"condicoes\":[[{\"codigoDoDado\":\"QUILOMBOLA\",\"operador\":\"IGUAL\",\"valor\":{}}]]}]}", HttpStatusCode.UnprocessableEntity)]
    [InlineData("", HttpStatusCode.BadRequest)]
    public async Task Criar_CorpoInvalido_RecusaComStatusEsperado(string corpo, HttpStatusCode status)
    {
        using HttpResponseMessage resposta = await EnviarAsync(corpo);
        resposta.StatusCode.Should().Be(status);
    }

    [Theory]
    [InlineData("IGUAL", "\"\\ud800\"")]
    [InlineData("ALGUM_DE", "[\"\\udc00\"]")]
    public async Task Criar_ValorComUnicodeInvalido_AcumulaRecusas(string operador, string valor)
    {
        string corpo = $$"""{"codigo":"LISTA","nome":"Lista","itens":[{"chave":"a","texto":"A","condicoes":[[{"codigoDoDado":"QUILOMBOLA","operador":"{{operador}}","valor":{{valor}}}]]},{"chave":"b","texto":""}]}""";
        using HttpResponseMessage resposta = await EnviarAsync(corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] erros = [.. json.RootElement.GetProperty("errors").EnumerateArray()];
        erros.Should().Contain(e => e.GetProperty("field").GetString() == "itens[0].condicoes[0][0].valor" && e.GetProperty("code").GetString() == "uniplus.configuracao.lista_de_conferencia.texto_nao_gravavel");
        erros.Should().Contain(e => e.GetProperty("field").GetString() == "itens[1].texto" && e.GetProperty("code").GetString() == "uniplus.configuracao.lista_de_conferencia.texto_obrigatorio");
    }

    private async Task<HttpResponseMessage> EnviarAsync(string corpo)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, "/api/configuracao/admin/listas-de-conferencia");
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = new StringContent(corpo, Encoding.UTF8, "application/json");
        return await client.SendAsync(pedido);
    }
}
