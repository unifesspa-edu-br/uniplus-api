namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class ConflitosDoRetornoDoInepEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task ListarMotivosDaIndicacaoDaNota_SolicitacaoAnonima_RetornaOsCincoCodigos()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await cliente.GetAsync("/api/selecao/vocabularios/motivos-da-indicacao-da-nota");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument documento = await LerAsync(resposta);
        string?[] codigos = [.. documento.RootElement.EnumerateArray().Select(item => item.GetProperty("codigo").GetString())];
        codigos.Should().BeEquivalentTo("SO_UMA_NOTA", "MAIOR_NOTA", "DESEMPATE_POR_AREA", "EMPATE", "NENHUMA_LINHA_CONCORRE");
    }

    [Fact]
    public async Task Obter_OcorrenciaInexistente_RetornaConflitoNaoEncontrado()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        string rota = cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, $"{rota}/{Guid.CreateVersion7()}");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.conflito_nao_encontrado");
    }

    [Fact]
    public async Task Listar_SemConflitos_RetornaListaVazia()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        string rota = cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        documento.RootElement.GetArrayLength().Should().Be(0);
    }

}
