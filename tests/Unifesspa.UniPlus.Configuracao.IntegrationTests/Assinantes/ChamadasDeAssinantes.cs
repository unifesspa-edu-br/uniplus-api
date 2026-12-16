namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>Um pedido ao cadastro de assinantes; a revisão do <c>If-Match</c> vai como o teste a escreve, inclusive malformada.</summary>
internal sealed record PedidoDeAssinantes(HttpMethod Metodo, string Url, object? Corpo = null, string? IfMatch = null);

/// <summary>Os pedidos e as concessões que os testes do cadastro de assinantes repetem.</summary>
internal static class ChamadasDeAssinantes
{
    public const string Conta = "leandro.viana";
    public const string CodigoNaoEncontrado = "uniplus.configuracao.cadastro_de_assinantes.nao_encontrado";
    public const string CodigoConviteIndisponivel = "uniplus.configuracao.cadastro_de_assinantes.convite_indisponivel";
    public const string PermissaoDeManter = "configuracao:assinantes:manter";
    public const string RevisaoValida = "\"1\"";

    public static string Colecao(Guid unidadeId) => $"/api/configuracao/unidades/{unidadeId}/assinantes";

    public static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, string conta, PedidoDeAssinantes pedido)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(pedido);
        using HttpRequestMessage request = new(pedido.Metodo, new Uri(pedido.Url, UriKind.Relative))
        {
            Content = pedido.Corpo is null ? null : JsonContent.Create(pedido.Corpo),
        };
        AdicionarCabecalhos(request, conta, pedido.IfMatch);
        return await client.SendAsync(request);
    }

    private static void AdicionarCabecalhos(HttpRequestMessage request, string conta, string? revisao)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (revisao is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", revisao);
        }
    }

    public static Task<Guid> ConcederNaUnidadeAsync(IServiceProvider servicos, string conta, Guid unidadeId, string permissao = PermissaoDeManter) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(servicos, conta, unidadeId, permissao);

    public static async Task<JsonElement> ProblemaAsync(HttpResponseMessage resposta)
    {
        ArgumentNullException.ThrowIfNull(resposta);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }

    /// <summary>O que identifica a recusa: status, tipo, título, detalhe e código, sem o <c>instance</c>, que muda a cada resposta.</summary>
    public static string Identidade(JsonElement problema) =>
        string.Join('|', new[] { "status", "type", "title", "detail", "code" }
            .Select(campo => problema.TryGetProperty(campo, out JsonElement valor)
                ? valor.ToString()
                : throw new InvalidOperationException($"O problema não traz o campo '{campo}'.")));
}
