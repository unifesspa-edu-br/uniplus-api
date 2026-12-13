namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

internal static class ComparacaoDaAnaliseDeTeste
{
    internal static async Task<(string? Codigo, string? Campo)[]> RecusasAsync(HttpResponseMessage resposta, HttpStatusCode status)
    {
        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        if (!corpo.TryGetProperty("errors", out JsonElement errors))
        {
            return [(corpo.GetProperty("code").GetString(), null)];
        }
        return [.. errors.EnumerateArray().Select(static e =>
            (e.GetProperty("code").GetString(), e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null))];
    }

    internal static async Task<(HttpResponseMessage Analise, HttpResponseMessage Envio)> CompararAsync(
        HttpClient client, Guid id, Guid edital, JsonObject documento, string etag, JsonObject valores)
    {
        using HttpRequestMessage analise = PedidoDeAnaliseDeTeste.Pedido(id, documento, etag);
        JsonObject corpoAnalise = new() { ["configuracao"] = documento.DeepClone() };
        JsonObject corpoEnvio = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(edital);
        corpoEnvio["configuracao"] = documento.DeepClone();
        foreach (KeyValuePair<string, JsonNode?> valor in valores)
        {
            corpoAnalise[valor.Key] = valor.Value?.DeepClone();
            corpoEnvio[valor.Key] = valor.Value?.DeepClone();
        }
        analise.Content = JsonContent.Create(corpoAnalise);
        HttpResponseMessage resposta = await client.SendAsync(analise);
        return (resposta, await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, id, corpoEnvio));
    }
}
