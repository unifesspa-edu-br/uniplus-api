namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using static ApoioDaImportacaoDeNotasDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class EdicoesDoEnemEndpointTests(CascadingFixture fixture)
{
    private const string Tipo = "application/vnd.uniplus.edicao-do-enem.v1+json";

    [Fact]
    public async Task Listar_EnvioERetorno_MostraEvolucaoDaSituacao()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await ConferirAsync(cliente, cenario, "POR_FAZER", 0, semEnvio: true);
        await cenario.EnvioAsync();
        await ConferirAsync(cliente, cenario, "RETORNO_AGUARDADO", 0);
        using HttpResponseMessage retorno = await ImportarAsync(cliente, cenario, Arquivo(0));
        retorno.StatusCode.Should().Be(HttpStatusCode.Created);
        await ConferirAsync(cliente, cenario, "CONCLUIDA", 1);
    }

    [Fact]
    public async Task Listar_SemInscricoes_NaoExigeEnvio()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        await ConferirAsync(cliente, cenario, "NAO_EXIGIDA", 0, semEnvio: true);
    }

    private static async Task ConferirAsync(HttpClient cliente, Cenario cenario, string situacao, int partes, bool semEnvio = false)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/etapas/{cenario.Processo.EtapaDoEnemId}/edicoes-do-enem";
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota);
        pedido.Headers.Accept.ParseAdd(Tipo);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be(Tipo);
        using JsonDocument documento = await LerAsync(resposta);
        JsonElement item = documento.RootElement.EnumerateArray().Single(e => e.GetProperty("edicao").GetString() == "2025");
        item.GetProperty("situacao").GetString().Should().Be(situacao);
        item.GetProperty("partesRecebidas").GetInt32().Should().Be(partes);
        if (semEnvio) item.GetProperty("ultimoEnvio").ValueKind.Should().Be(JsonValueKind.Null);
        else item.GetProperty("ultimoEnvio").GetProperty("totalDePartes").GetInt32().Should().Be(1);
    }
}
