namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

internal static class ConsultaDoAndamentoDeTeste
{
    internal const string Midia = "application/vnd.uniplus.andamento-fases-do-processo.v1+json";

    internal static async Task<JsonObject> ConsultarAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Get, Rota(processo));
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Midia));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().BeNull();
        return JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
    }

    internal static Task<HttpResponseMessage> ConsultarComoAsync(HttpClient cliente, Guid processo, string conta) =>
        RequisicoesAutenticadas.GetAsync(cliente, conta, Rota(processo), Midia);

    private static string Rota(Guid processo) => $"/api/selecao/processos-seletivos/{processo}/andamento-fases";
}
