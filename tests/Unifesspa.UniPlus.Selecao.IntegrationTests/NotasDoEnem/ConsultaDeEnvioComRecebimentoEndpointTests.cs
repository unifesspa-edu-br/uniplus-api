namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoRecebimentoDeRetornoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class ConsultaDeEnvioComRecebimentoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Obter_AposReceberRetorno_DevolveRecebimentoDaParte()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid envio = await cenario.EnvioAsync();
        using HttpResponseMessage importacao = await ImportarNaParteAsync(client, cenario, Arquivo(0), envio);
        (Guid lote, Guid recebimento) = await ConferirRespostaAsync(importacao, HttpStatusCode.Created, envio, true, true);
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/etapas/{cenario.Processo.EtapaDoEnemId}/edicoes-do-enem/{Edicao}/envios-ao-inep/{envio}";
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument documento = await LerAsync(resposta);
        ConferirRecebimento(documento.RootElement, lote, recebimento);
    }

    private static void ConferirRecebimento(JsonElement raiz, Guid lote, Guid recebimento)
    {
        raiz.GetProperty("partesRecebidas").GetInt32().Should().Be(1);
        JsonElement registro = raiz.GetProperty("partes")[0].GetProperty("recebimentos")[0];
        registro.GetProperty("id").GetGuid().Should().Be(recebimento);
        registro.GetProperty("importacaoId").GetGuid().Should().Be(lote);
        registro.GetProperty("recebidoEm").GetDateTimeOffset().Should().NotBe(default);
        registro.TryGetProperty("recebidoPorNome", out _).Should().BeFalse();
    }
}
