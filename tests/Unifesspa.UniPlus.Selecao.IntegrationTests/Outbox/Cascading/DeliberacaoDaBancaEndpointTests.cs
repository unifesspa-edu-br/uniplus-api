namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(CascadingCollection.Name)]
public sealed class DeliberacaoDaBancaEndpointTests(CascadingFixture ambienteDeTeste)
{
    [Fact(DisplayName = "A banca recusa modo desconhecido sem repetir o valor e aceita o modo válido")]
    public async Task DefinirEtapas_ModoDeDeliberacao_ValidaCodigoSemRepetirValor()
    {
        (Guid processoId, _) = await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(ambienteDeTeste.Factory, nameof(DeliberacaoDaBancaEndpointTests));
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(ambienteDeTeste.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        using HttpClient client = ambienteDeTeste.Factory.CreateClient();
        JsonArray etapas = Etapas(catalogos.TipoBancaId);
        JsonNode regra = etapas[1]!["bancas"]![0]!["regraDeDeliberacao"]!;
        regra["modo"] = "colegiado";
        using HttpResponseMessage invalida = await EnviarAsync(client, processoId, etapas);
        await ConferirRecusaAsync(invalida);
        regra["modo"] = "COLEGIADA_COM_VOTACAO";
        using HttpResponseMessage valida = await EnviarAsync(client, processoId, etapas);
        valida.StatusCode.Should().Be(HttpStatusCode.NoContent, await valida.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "A banca sem o modo de deliberação, ausente ou nulo, é recusada como o modo desconhecido, junto das demais recusas, e nada é gravado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefinirEtapas_ModoAusenteOuNulo_Recusa422ComOCodigoDoModoJuntoDasDemais(bool nulo)
    {
        (Guid processoId, _) = await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(ambienteDeTeste.Factory, nameof(DeliberacaoDaBancaEndpointTests));
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(ambienteDeTeste.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        using HttpClient client = ambienteDeTeste.Factory.CreateClient();

        using HttpResponseMessage resposta = await EnviarAsync(client, processoId, EtapasSemOModo(catalogos.TipoBancaId, nulo));

        await ConferirModoEOutraRecusaAsync(resposta);
    }

    private static JsonArray EtapasSemOModo(Guid tipoBancaId, bool nulo)
    {
        JsonArray etapas = Etapas(tipoBancaId);
        JsonObject regra = etapas[1]!["bancas"]![0]!["regraDeDeliberacao"]!.AsObject();
        regra["integrantes"] = 0;
        if (nulo)
        {
            regra["modo"] = null;
        }
        else
        {
            regra.Remove("modo");
        }

        return etapas;
    }

    private static async Task ConferirModoEOutraRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        (string? Campo, string? Codigo)[] recusas = [.. JsonSerializer.Deserialize<JsonElement>(corpo).GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))];
        recusas.Should().Contain(("etapas[1].bancas[0].regraDeDeliberacao.modo", "uniplus.selecao.banca.modo_de_deliberacao_invalido"));
        recusas.Should().Contain(recusa => recusa.Campo != null && recusa.Campo.StartsWith("etapas[1].bancas[0].regraDeDeliberacao.", StringComparison.Ordinal)
            && !recusa.Campo.EndsWith(".modo", StringComparison.Ordinal));
    }

    private static JsonArray Etapas(Guid tipoBancaId)
    {
        JsonArray etapas = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.EtapasIniciais(tipoBancaId))!.AsArray();
        foreach (JsonNode? etapa in etapas)
        {
            etapa!["faseCodigo"] = "RESULTADO_FINAL";
        }

        return etapas;
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().NotContain("colegiado");
        JsonElement problema = JsonSerializer.Deserialize<JsonElement>(corpo);
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.banca.modo_de_deliberacao_invalido");
        problema.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString())
            .Should().Contain("etapas[1].bancas[0].regraDeDeliberacao.modo");
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, Guid processoId, JsonArray etapas)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{processoId}/etapas", UriKind.Relative))
        { Content = JsonContent.Create(etapas) };
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await client.SendAsync(request);
    }
}
