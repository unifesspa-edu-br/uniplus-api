namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using AwesomeAssertions;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ContratoDaManifestacaoDeInteresseDaFaseTests(CascadingFixture fixture)
{
    [Fact]
    public async Task OpenApi_DeclaracaoDaFase_CampoObrigatorioEAnulavel()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using JsonDocument documento = JsonDocument.Parse(await cliente.GetStringAsync(new Uri("/openapi/selecao.json", UriKind.Relative)));
        JsonElement raiz = documento.RootElement;
        JsonElement operacao = raiz.GetProperty("paths").GetProperty(
            "/api/selecao/processos-seletivos/{processoSeletivoId}/fases/{faseId}/manifestacao-de-interesse").GetProperty("get");
        operacao.GetProperty("operationId").GetString().Should().Be("ObterManifestacaoDeInteresseDaFase");
        JsonElement respostas = operacao.GetProperty("responses");
        respostas.EnumerateObject().Select(static item => item.Name).Should().BeEquivalentTo(["200", "401", "403", "404", "406", "422"]);
        respostas.GetProperty("200").GetProperty("content").EnumerateObject().Select(static item => item.Name)
            .Should().Contain("application/vnd.uniplus.manifestacao-de-interesse-da-fase.v1+json");
        ConferirCampo(raiz);
    }

    private static void ConferirCampo(JsonElement raiz)
    {
        JsonElement esquemas = raiz.GetProperty("components").GetProperty("schemas");
        JsonElement dto = esquemas.GetProperty("ManifestacaoDeInteresseDaFaseDto");
        dto.GetProperty("required").EnumerateArray().Select(static item => item.GetString()).Should().Contain("manifestacaoDeInteresse");
        JsonElement alternativas = dto.GetProperty("properties").GetProperty("manifestacaoDeInteresse").GetProperty("oneOf");
        alternativas.EnumerateArray().Any(static item => item.TryGetProperty("type", out JsonElement tipo) && tipo.GetString() == "null").Should().BeTrue();
        JsonElement codigos = esquemas.GetProperty("ManifestacaoDeInteresseCodigo").GetProperty("enum");
        codigos.EnumerateArray().Select(static item => item.GetString()).Should().BeEquivalentTo(["UMA_VEZ", "CONFIRMA_A_CADA_CHAMADA"]);
    }
}
