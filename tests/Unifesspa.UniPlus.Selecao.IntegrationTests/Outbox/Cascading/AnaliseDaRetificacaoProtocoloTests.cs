namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoProtocoloTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_VersaoRetificadaDesdeALeitura_Retorna412SemPartes()
    {
        (HttpClient client, Guid id, Guid edital) = await PublicadoAsync(fixture, nameof(Analisar_VersaoRetificadaDesdeALeitura_Retorna412SemPartes));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpResponseMessage envio = await EnviarComAConfiguracaoAsync(client, id, edital, documento.DeepClone().AsObject());
        envio.StatusCode.Should().Be(HttpStatusCode.NoContent, await envio.Content.ReadAsStringAsync());
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.TryGetProperty("partesAlteradas", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Analisar_MudancaDesfeita_NaoMostraParteAlterada()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_MudancaDesfeita_NaoMostraParteAlterada));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        JsonNode fim = documento["cronograma"]!["fases"]![0]!["fim"]!.DeepClone();
        MudarOFimDaPrimeiraFase(documento, 1);
        documento["cronograma"]!["fases"]![0]!["fim"] = fim;
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("partesAlteradas").GetArrayLength().Should().Be(0);
    }
}
