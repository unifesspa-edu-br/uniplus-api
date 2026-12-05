namespace Unifesspa.UniPlus.Selecao.IntegrationTests;

using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using Unifesspa.UniPlus.IntegrationTests.Fixtures;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ConteudoDoTermoNoOpenApiTests(CascadingFixture fixture)
{
    [Theory(DisplayName = "O conteúdo do termo publica nome, texto, base legal e resumo, e nada mais")]
    [InlineData("ConteudoDoTermoDto")]
    [InlineData("ConteudoDoTermoExigidoDto")]
    public async Task OpenApi_ConteudoDoTermo_PublicaOsCamposDoConteudo(string nome)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using JsonDocument spec = JsonDocument.Parse(await client.GetStringAsync(new Uri("/openapi/selecao.json", UriKind.Relative)));
        JsonElement propriedades = spec.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(nome).GetProperty("properties");

        propriedades.EnumerateObject().Select(static propriedade => propriedade.Name)
            .Should().BeEquivalentTo(["nome", "texto", "baseLegal", "hashVersao"]);
    }
}
