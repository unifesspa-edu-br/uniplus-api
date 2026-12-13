namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

internal static class PedidoDeAnaliseDeTeste
{
    internal static async Task<HttpRequestMessage> PedidoAsync(HttpClient client, Guid id)
    {
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        return Pedido(id, documento, etag);
    }

    internal static HttpRequestMessage Pedido(Guid id, JsonObject documento, string etag)
    {
        JsonObject corpo = new() { ["configuracao"] = documento.DeepClone() };
        HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(id, corpo, etag, Guid.CreateVersion7().ToString("N"));
        pedido.RequestUri = new Uri($"/api/selecao/processos-seletivos/{id}/retificacoes/analise", UriKind.Relative);
        pedido.Headers.Remove("Idempotency-Key");
        return pedido;
    }
}
