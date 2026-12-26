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
public sealed class AnaliseDaRetificacaoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_ReferenciaInexistente_RetornaRecusaNoCampo()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_ReferenciaInexistente_RetornaRecusaNoCampo));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"] = "TIPO_INEXISTENTE";
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
            erro.GetProperty("field").GetString() == "identificacao.tipoDeAtoDeReferenciaDaAnalise"
            && erro.GetProperty("code").GetString() == "uniplus.selecao.processo_seletivo.tipo_de_ato_sem_versao_vigente");
    }

    [Fact]
    public async Task Analisar_SemMudanca_RetornaPartesVaziasSemETag()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_SemMudanca_RetornaPartesVaziasSemETag));
        using HttpRequestMessage pedido = await PedidoAsync(client, id);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().BeNull();
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("partesAlteradas").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Analisar_ComCronogramaAlterado_RetornaCronograma()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_ComCronogramaAlterado_RetornaCronograma));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        MudarOFimDaPrimeiraFase(documento, 1);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("partesAlteradas").EnumerateArray().Select(p => p.GetProperty("nome").GetString()).Should().Equal("Cronograma");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired)]
    [InlineData("sem-aspas", HttpStatusCode.BadRequest)]
    [InlineData("\"outra-versao\"", HttpStatusCode.PreconditionFailed)]
    public async Task Analisar_PrecondicaoInvalida_RetornaRecusa(string? valor, HttpStatusCode esperado)
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_PrecondicaoInvalida_RetornaRecusa));
        using HttpRequestMessage pedido = await PedidoAsync(client, id);
        pedido.Headers.Remove("If-Match");
        if (valor is not null) pedido.Headers.TryAddWithoutValidation("If-Match", valor);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Analisar_EmParalelo_RetornaResultadosIguais()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_EmParalelo_RetornaResultadosIguais));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage primeiro = Pedido(id, documento, etag);
        using HttpRequestMessage segundo = Pedido(id, documento, etag);
        HttpResponseMessage[] respostas = await Task.WhenAll(client.SendAsync(primeiro), client.SendAsync(segundo));
        using HttpResponseMessage a = respostas[0];
        using HttpResponseMessage b = respostas[1];
        a.StatusCode.Should().Be(HttpStatusCode.OK);
        b.StatusCode.Should().Be(HttpStatusCode.OK);
        (await a.Content.ReadAsStringAsync()).Should().Be(await b.Content.ReadAsStringAsync());
    }

}
