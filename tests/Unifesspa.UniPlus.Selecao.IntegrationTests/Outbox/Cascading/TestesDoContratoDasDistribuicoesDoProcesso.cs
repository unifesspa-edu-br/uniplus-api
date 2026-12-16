namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class TestesDoContratoDasDistribuicoesDoProcesso : IAsyncLifetime
{
    private readonly ApoioDoCenarioDeIndicadores _apoio;
    public TestesDoContratoDasDistribuicoesDoProcesso(CascadingFixture cenario) => _apoio = new(cenario);
    public Task InitializeAsync() => _apoio.LimparConcessoesAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task OpenApi_Consulta_DeveDeclararContrato()
    {
        using HttpResponseMessage resposta = await _apoio.EnviarAsync(null, "/openapi/selecao.json", null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement operacao = documento.RootElement.GetProperty("paths")
            .GetProperty("/api/selecao/processos-seletivos/{id}/distribuicoes").GetProperty("get");
        operacao.GetProperty("operationId").GetString().Should().Be("ObterDistribuicoesDoProcesso");
        operacao.GetProperty("description").GetString().Should().Contain("candidatosPorVaga").And.Contain("Nenhum dado de candidato");
        JsonElement respostas = operacao.GetProperty("responses");
        respostas.EnumerateObject().Select(item => item.Name).Should().BeEquivalentTo(["200", "401", "403", "404", "406"]);
        respostas.GetProperty("200").GetProperty("content").EnumerateObject().Select(item => item.Name)
            .Should().Equal("application/vnd.uniplus.distribuicoes-do-processo.v1+json");
    }
}
