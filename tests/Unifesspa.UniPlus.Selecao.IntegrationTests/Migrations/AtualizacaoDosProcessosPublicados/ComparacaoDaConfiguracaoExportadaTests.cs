namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class ComparacaoDaConfiguracaoExportadaTests
{
    [Fact]
    public void Comparar_CampoEnviadoAusente_IndicaOCaminho()
    {
        JsonObject enviado = JsonNode.Parse("""{"nome":"Processo fictício"}""")!.AsObject();
        JsonObject exportado = JsonNode.Parse("{}")!.AsObject();
        ComparacaoDaConfiguracaoExportada.Divergencia(enviado, exportado).Should().Be("$.nome");
    }

    [Fact]
    public void Comparar_OrdemDeOcupacaoTrocada_IndicaOCaminho()
    {
        JsonObject enviado = JsonNode.Parse("""{"preenchimentoDasVagas":{"ordemDeOcupacao":["AC","AC_PCD"]}}""")!.AsObject();
        JsonObject exportado = JsonNode.Parse("""{"preenchimentoDasVagas":{"ordemDeOcupacao":["AC_PCD","AC"]}}""")!.AsObject();
        ComparacaoDaConfiguracaoExportada.Divergencia(enviado, exportado).Should().Be("$.preenchimentoDasVagas.ordemDeOcupacao[0]");
    }

    [Fact]
    public void Comparar_DestinoDoRemanejamentoTrocado_IndicaOCaminho()
    {
        JsonObject enviado = JsonNode.Parse("""{"preenchimentoDasVagas":{"quadroDeRemanejamento":[{"modalidadeCodigo":"AC_PCD","destinos":["AC"]}]}}""")!.AsObject();
        JsonObject exportado = JsonNode.Parse("""{"preenchimentoDasVagas":{"quadroDeRemanejamento":[{"modalidadeCodigo":"AC_PCD","destinos":["LI_EP"]}]}}""")!.AsObject();
        ComparacaoDaConfiguracaoExportada.Divergencia(enviado, exportado).Should().NotBeNull();
    }
    [Fact]
    public void Comparar_ItemAusenteEmListaSemOrdem_IndicaOIndiceDoItem()
    {
        JsonObject enviado = JsonNode.Parse("""{"modalidades":["AC","LI_EP","LB_EP"]}""")!.AsObject();
        JsonObject exportado = JsonNode.Parse("""{"modalidades":["LB_EP","AC"]}""")!.AsObject();
        ComparacaoDaConfiguracaoExportada.Divergencia(enviado, exportado).Should().Be("$.modalidades[1]");
    }

}
