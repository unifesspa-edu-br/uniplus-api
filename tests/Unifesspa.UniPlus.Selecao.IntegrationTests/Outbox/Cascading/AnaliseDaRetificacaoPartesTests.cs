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
public sealed class AnaliseDaRetificacaoPartesTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_SoCronogramaAlterado_RetornaNomeEPonteiro()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_SoCronogramaAlterado_RetornaNomeEPonteiro));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        MudarOFimDaPrimeiraFase(documento, 1);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        Partes(corpo).Should().Equal(("Cronograma", "/cronograma"));
    }

    [Fact]
    public async Task Analisar_CronogramaEVagasAlterados_RetornaPartesNaOrdemDoDocumento()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_CronogramaEVagasAlterados_RetornaPartesNaOrdemDoDocumento));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        MudarOFimDaPrimeiraFase(documento, 1);
        JsonNode distribuicao = documento["distribuicaoVagas"]![0]!;
        distribuicao["vagasOfertadasBase"] = distribuicao["vagasOfertadasBase"]!.GetValue<int>() + 1;
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        Partes(corpo).Should().Equal(("Cronograma", "/cronograma"), ("Distribuição de vagas", "/distribuicaoVagas"));
    }

    [Fact]
    public async Task Analisar_NomeDescritivoAlterado_NaoMostraParteAlterada()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_NomeDescritivoAlterado_NaoMostraParteAlterada));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        documento["cronograma"]!["fases"]![0]!["unidadeResponsavelNome"] = "Unidade renomeada";
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        Partes(corpo).Should().BeEmpty();
    }

    private static (string? Nome, string? Ponteiro)[] Partes(JsonElement corpo) =>
        [.. corpo.GetProperty("partesAlteradas").EnumerateArray().Select(p =>
            (p.GetProperty("nome").GetString(), p.GetProperty("ponteiro").GetString()))];
}
