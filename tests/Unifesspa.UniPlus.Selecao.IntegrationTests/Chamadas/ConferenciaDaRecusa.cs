namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

/// <summary>Confere que a rota recusou o pedido com o status e o código de erro esperados.</summary>
internal static class ConferenciaDaRecusa
{
    public static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(codigo);
    }
}
