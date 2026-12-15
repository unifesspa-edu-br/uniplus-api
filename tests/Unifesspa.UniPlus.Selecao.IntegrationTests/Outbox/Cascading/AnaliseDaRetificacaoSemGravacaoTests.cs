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
public sealed class AnaliseDaRetificacaoSemGravacaoTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Analisar_ComOuSemRecusas_NaoGrava(bool comRecusas)
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_ComOuSemRecusas_NaoGrava));
        await AguardarAPublicacaoAssentadaAsync(fixture, id);
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        if (comRecusas) pedido.Content = JsonContent.Create(new { configuracao = documento, periodoInscricaoInicio = "2026-03-01T23:45:00-03:00", periodoInscricaoFim = "2026-03-30T23:45:00-03:00" });
        (string[] Versoes, string[] Motivos, string[] Atos, string[] Documentos, string Situacao, string[] Mensagens) antes = await RetratoDaAnaliseNoBanco.LerAsync(fixture, id);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("errors").GetArrayLength().Should().Match(n => comRecusas ? n > 0 : n == 0);
        (await RetratoDaAnaliseNoBanco.LerAsync(fixture, id)).Should().BeEquivalentTo(antes);
    }

    [Fact]
    public async Task Analisar_BaseAntiga_NaoGrava()
    {
        (HttpClient client, Guid id, Guid edital) = await PublicadoAsync(fixture, nameof(Analisar_BaseAntiga_NaoGrava));
        await AguardarAPublicacaoAssentadaAsync(fixture, id);
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpResponseMessage envio = await EnviarComAConfiguracaoAsync(client, id, edital, documento.DeepClone().AsObject());
        envio.StatusCode.Should().Be(HttpStatusCode.NoContent, await envio.Content.ReadAsStringAsync());
        (string[] Versoes, string[] Motivos, string[] Atos, string[] Documentos, string Situacao, string[] Mensagens) antes = await RetratoDaAnaliseNoBanco.LerAsync(fixture, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, await resposta.Content.ReadAsStringAsync());
        (await RetratoDaAnaliseNoBanco.LerAsync(fixture, id)).Should().BeEquivalentTo(antes);
    }
    [Theory]
    [InlineData("RASCUNHO")]
    [InlineData("ENCERRADO")]
    [InlineData("CANCELADO")]
    public async Task Analisar_SituacaoInvalida_NaoGrava(string situacao)
    {
        (HttpClient client, Guid id) = await SituacaoParaAnaliseDeTeste.PrepararAsync(fixture, situacao);
        using HttpRequestMessage pedido = await SituacaoParaAnaliseDeTeste.PedidoValidoAsync(fixture, client, id, situacao);
        (string[] Versoes, string[] Motivos, string[] Atos, string[] Documentos, string Situacao, string[] Mensagens) antes = await RetratoDaAnaliseNoBanco.LerAsync(fixture, id);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await RetratoDaAnaliseNoBanco.LerAsync(fixture, id)).Should().BeEquivalentTo(antes);
    }

}
