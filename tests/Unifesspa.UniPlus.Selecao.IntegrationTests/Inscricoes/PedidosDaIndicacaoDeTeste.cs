namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>Os pedidos que uma conta faz às rotas da indicação da banca e da análise dos cadastros, e a leitura das respostas.</summary>
internal sealed class PedidosDaIndicacaoDeTeste(CascadingFixture fixture)
{
    /// <summary>A conta que faz o pedido quando o teste não diz outra.</summary>
    internal string Conta { get; } = $"unidade.ficticia.{Guid.NewGuid():N}";

    internal async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo, string rota, object? corpo = null, string? chave = null, string? conta = null)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await EnviarPorAsync(cliente, metodo, rota, corpo, chave, conta);
    }

    internal async Task<HttpResponseMessage> EnviarPorAsync(
        HttpClient cliente, HttpMethod metodo, string rota, object? corpo, string? chave = null, string? conta = null)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        if (chave is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta ?? Conta);
        return await cliente.SendAsync(pedido);
    }

    /// <summary>O endereço da página seguinte, que a resposta traz no cabeçalho.</summary>
    internal static string ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',').Select(static parte => parte.Trim())
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute).PathAndQuery;
    }

    /// <summary>As convocações da página, na ordem em que vieram.</summary>
    internal static Guid[] Convocacoes(JsonElement pagina) =>
        [.. pagina.EnumerateArray().Select(static item => item.GetProperty("convocacaoId").GetGuid())];
}
