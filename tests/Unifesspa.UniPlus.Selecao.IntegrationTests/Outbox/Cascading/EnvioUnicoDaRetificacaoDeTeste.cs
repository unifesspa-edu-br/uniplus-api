namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// O envio único da retificação como o operador o faz: lê o documento e o ETag da versão vigente e devolve o pedido com o
/// documento sem mudança e o <c>If-Match</c> da versão que ele leu. Cada teste muda só o que quer provar.
/// </summary>
internal static class EnvioUnicoDaRetificacaoDeTeste
{
    private const string TipoDeMidiaDaConfiguracao = "application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json";

    /// <summary>
    /// O documento da versão vigente e o ETag dela, lidos pelo endpoint de exportação. O processo sem versão publicada (rascunho
    /// ou inexistente) não tem o que ler: devolve o documento vazio e o curinga, e a recusa que o teste prova vem do próprio pedido.
    /// </summary>
    internal static async Task<(JsonObject Documento, string ETag)> LerAVersaoVigenteAsync(HttpClient client, Guid processoId)
    {
        using HttpResponseMessage resposta = await ExportarAsync(client, processoId).ConfigureAwait(false);
        if (resposta.StatusCode != HttpStatusCode.OK)
        {
            return (new JsonObject(), "*");
        }

        string corpo = await resposta.Content.ReadAsStringAsync().ConfigureAwait(false);

        return (JsonNode.Parse(corpo)!.AsObject(), resposta.Headers.ETag!.Tag);
    }

    internal static async Task<HttpResponseMessage> ExportarAsync(HttpClient cliente, Guid processo, int? versao = null)
    {
        string consulta = versao is null ? string.Empty : $"?versao={versao}";
        using HttpRequestMessage leitura = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao{consulta}", UriKind.Relative));
        Autenticar(leitura);
        leitura.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(TipoDeMidiaDaConfiguracao));
        return await cliente.SendAsync(leitura).ConfigureAwait(false);
    }

    /// <summary>
    /// Acrescenta ao corpo o documento da versão vigente, sem mudança, e põe o <c>If-Match</c> dela no pedido.
    /// O corpo que já traz <c>configuracao</c> é mantido: o teste escolheu o que enviar.
    /// </summary>
    internal static async Task PrepararAsync(HttpClient client, Guid processoId, JsonObject corpo, HttpRequestMessage pedido)
    {
        ArgumentNullException.ThrowIfNull(corpo);
        ArgumentNullException.ThrowIfNull(pedido);
        (JsonObject documento, string etag) = await LerAVersaoVigenteAsync(client, processoId).ConfigureAwait(false);
        corpo["configuracao"] ??= documento;
        pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        pedido.Content = JsonContent.Create(corpo);
    }

    /// <summary>O pedido da retificação com o corpo dado e o documento da versão vigente.</summary>
    internal static async Task<HttpRequestMessage> PedidoAsync(HttpClient client, Guid processoId, object corpo, string? chaveDeIdempotencia = null)
    {
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/retificacoes", UriKind.Relative));
        Autenticar(pedido);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chaveDeIdempotencia ?? Guid.CreateVersion7().ToString("N"));
        JsonObject json = corpo as JsonObject ?? JsonSerializer.SerializeToNode(corpo)!.AsObject();
        await PrepararAsync(client, processoId, json, pedido).ConfigureAwait(false);

        return pedido;
    }

    /// <summary>
    /// O pedido da retificação com o corpo completo, o <c>If-Match</c> e a chave dados: o teste que repete o envio ou o faz de dois
    /// lados ao mesmo tempo monta cada pedido com o mesmo estado lido, em vez de reler a versão vigente.
    /// </summary>
    internal static HttpRequestMessage PedidoCom(Guid processoId, JsonObject corpoCompleto, string ifMatch, string chaveDeIdempotencia)
    {
        ArgumentNullException.ThrowIfNull(corpoCompleto);
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/retificacoes", UriKind.Relative));
        Autenticar(pedido);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chaveDeIdempotencia);
        pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        pedido.Content = JsonContent.Create(corpoCompleto);

        return pedido;
    }

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, Guid processoId, object corpo, string? chaveDeIdempotencia = null)
    {
        using HttpRequestMessage pedido = await PedidoAsync(client, processoId, corpo, chaveDeIdempotencia).ConfigureAwait(false);

        return await client.SendAsync(pedido).ConfigureAwait(false);
    }

    private static void Autenticar(HttpRequestMessage pedido)
    {
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
    }
}
