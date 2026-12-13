namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoProtocoloAdicionalTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_CorpoAcimaDoLimite_Retorna413()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_CorpoAcimaDoLimite_Retorna413));
        using HttpRequestMessage pedido = await PedidoAsync(client, id);
        pedido.Content = new StringContent("{\"configuracao\":\"" + new string('a', (2 * 1024 * 1024) + 1) + "\"}", Encoding.UTF8, "application/json");
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    [Theory]
    [InlineData("RASCUNHO")]
    [InlineData("ENCERRADO")]
    [InlineData("CANCELADO")]
    public async Task Analisar_SituacaoInvalida_RetornaTituloECodigo(string situacao)
    {
        (HttpClient client, Guid id) = await SituacaoParaAnaliseDeTeste.PrepararAsync(fixture, situacao);
        using HttpRequestMessage pedido = await SituacaoParaAnaliseDeTeste.PedidoValidoAsync(fixture, client, id, situacao);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("title").GetString().Should().Be("A situação do processo seletivo não permite esta operação");
        corpo.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.transicao_invalida");
    }

    [Fact]
    public async Task Analisar_GeoIndisponivel_Retorna503()
    {
        (HttpClient client, Guid id, Guid edital) = await PublicadoComMunicipioAsync();
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        await using WebApplicationFactory<HostAssemblyMarker> host = ClienteDoRascunhoDeTeste.HostComGeo(fixture, new FakeConferenciaEnderecoGeo().Indisponivel());
        using HttpClient clienteSemGeo = host.CreateClient();
        using HttpResponseMessage resposta = await clienteSemGeo.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("title").GetString().Should().Be("Não foi possível conferir os municípios e endereços agora");
        using HttpResponseMessage envio = await EnviarComAConfiguracaoAsync(clienteSemGeo, id, edital, documento);
        envio.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await envio.Content.ReadAsStringAsync());
        JsonElement corpoDoEnvio = await envio.Content.ReadFromJsonAsync<JsonElement>();
        corpoDoEnvio.GetProperty("title").GetString().Should().Be(corpo.GetProperty("title").GetString());
    }

    private async Task<(HttpClient Client, Guid Id, Guid Edital)> PublicadoComMunicipioAsync()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid id, Guid abertura) = await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(fixture.Factory, nameof(PublicadoComMunicipioAsync),
            processo =>
            {
                LeituraDaProvaPresencialEndpointTests.PedirACidadeDeProvaNaInscricao(processo);
                processo.DefinirProvaPresencial(true, [new("1504208", "PA")], 100).IsSuccess.Should().BeTrue();
            });
        await using WebApplicationFactory<HostAssemblyMarker> host = ClienteDoRascunhoDeTeste.HostComGeo(fixture,
            new FakeConferenciaEnderecoGeo().ComMunicipio("1504208", "PA", "Marabá"));
        using HttpClient client = host.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, id, abertura);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (fixture.Factory.CreateClient(), id, await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, id));
    }
}
