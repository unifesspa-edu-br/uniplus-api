namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoPeriodoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_PeriodoComOffset_AceitaOFormatoEConfereOValor()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_PeriodoComOffset_AceitaOFormatoEConfereOValor));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        pedido.Content = JsonContent.Create(new { configuracao = documento, periodoInscricaoInicio = "2026-03-01T23:45:00-03:00", periodoInscricaoFim = "2026-03-30T23:45:00-03:00" });
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("errors").GetArrayLength().Should().BeGreaterThan(0);
    }
}
