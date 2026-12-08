namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.BaseLegalDoFada;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AtualizacaoDaBaseInexistenteTests(ConfiguracaoEndpointFixture fixture)
{
    [Fact]
    public async Task Atualizar_InexistenteEIdentificacaoVazia_RetornaAmbasAsRecusas()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Pedido();
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.base_legal_do_fada.identificacao_obrigatoria");
        JsonElement[] erros = corpo.RootElement.GetProperty("errors").EnumerateArray().ToArray();
        erros.Select(e => e.GetProperty("code").GetString()).Should().Equal("uniplus.configuracao.base_legal_do_fada.identificacao_obrigatoria", "uniplus.configuracao.base_legal_do_fada.nao_encontrado");
        erros[0].GetProperty("field").GetString().Should().Be("identificacao");
        erros[1].TryGetProperty("field", out _).Should().BeFalse();
    }
    private static HttpRequestMessage Pedido()
    {
        HttpRequestMessage pedido = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/bases-legais-fada/{Guid.Empty}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { id = Guid.Empty, tipoInstrumento = "PORTARIA", identificacao = "", descricao = "Descrição", municipios = new[] { new { codigoIbge = "1504208", nome = "Marabá", uf = "PA" } } });
        return pedido;
    }

}
