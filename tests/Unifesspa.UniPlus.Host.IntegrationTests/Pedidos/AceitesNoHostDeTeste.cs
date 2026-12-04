namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

internal static class AceitesNoHostDeTeste
{
    public static async Task<HttpClient> PrepararAsync(HttpClient pessoa, HttpClient? resultado = null)
    {
        await RegistrarSePendenteAsync(pessoa);
        if (resultado is not null)
        {
            pessoa.Dispose();
        }

        return resultado ?? pessoa;
    }

    public static async Task RegistrarSePendenteAsync(HttpClient pessoa)
    {
        foreach (Guid versao in await VersoesPendentesAsync(pessoa))
        {
            await AceitarAsync(pessoa, versao);
        }
    }

    // Com o catálogo desatualizado a decisão de acesso é recusada com 503: a pendência só pode ser lida depois da conciliação.
    private static async Task<List<Guid>> VersoesPendentesAsync(HttpClient pessoa)
    {
        using HttpRequestMessage consulta = new(HttpMethod.Get, "/api/autorizacao/aceites-pendentes");
        consulta.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.aceite-pendente.v1+json"));
        using HttpResponseMessage resposta = await pessoa.SendAsync(consulta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        if (resposta.StatusCode == HttpStatusCode.ServiceUnavailable && corpo.Contains("uniplus.autorizacao.catalogo.desatualizado", StringComparison.Ordinal))
        {
            return [];
        }

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);

        return [.. documento.RootElement.EnumerateArray().Select(static p => p.GetProperty("versao").GetProperty("id").GetGuid())];
    }

    public static async Task ConferirBloqueioAsync(HttpResponseMessage resposta)
    {
        using (resposta)
        {
            resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.auth.aceite_do_termo_de_confidencialidade_pendente");
        }
    }

    private static async Task AceitarAsync(HttpClient pessoa, Guid versao)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, $"/api/autorizacao/termos-de-responsabilidade/versoes/{versao}/aceites");
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await pessoa.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }
}
