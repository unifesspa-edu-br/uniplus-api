namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal static class PreenchimentoDaRetificacao
{
    private const string Documento = """
{
    "regraDeOcupacao": {
      "codigo": "OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA",
      "versao": "v2"
    },
    "ordemDeOcupacao": [
      "AC",
      "LI_EP",
      "LI_PCD",
      "LI_Q",
      "LI_PPI",
      "LB_EP",
      "LB_PCD",
      "LB_Q",
      "LB_PPI",
      "AC_PCD"
    ],
    "regraDoQuadroDeRemanejamento": {
      "codigo": "QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA",
      "versao": "v1"
    },
    "quadroDeRemanejamento": [
      {
        "modalidadeCodigo": "AC"
      },
      {
        "modalidadeCodigo": "AC_PCD",
        "destinos": [
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LI_EP",
        "destinos": [
          "LB_PPI",
          "LB_Q",
          "LB_PCD",
          "LB_EP",
          "LI_PPI",
          "LI_Q",
          "LI_PCD",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LI_PCD",
        "destinos": [
          "LB_PPI",
          "LB_Q",
          "LB_PCD",
          "LB_EP",
          "LI_PPI",
          "LI_Q",
          "LI_EP",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LI_Q",
        "destinos": [
          "LB_PPI",
          "LB_Q",
          "LB_PCD",
          "LB_EP",
          "LI_PPI",
          "LI_PCD",
          "LI_EP",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LI_PPI",
        "destinos": [
          "LB_PPI",
          "LB_Q",
          "LB_PCD",
          "LB_EP",
          "LI_Q",
          "LI_PCD",
          "LI_EP",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LB_EP",
        "destinos": [
          "LB_PPI",
          "LB_Q",
          "LB_PCD",
          "LI_PPI",
          "LI_Q",
          "LI_PCD",
          "LI_EP",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LB_PCD",
        "destinos": [
          "LB_PPI",
          "LB_Q",
          "LB_EP",
          "LI_PPI",
          "LI_Q",
          "LI_PCD",
          "LI_EP",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LB_Q",
        "destinos": [
          "LB_PPI",
          "LB_PCD",
          "LB_EP",
          "LI_PPI",
          "LI_Q",
          "LI_PCD",
          "LI_EP",
          "AC"
        ]
      },
      {
        "modalidadeCodigo": "LB_PPI",
        "destinos": [
          "LB_Q",
          "LB_PCD",
          "LB_EP",
          "LI_PPI",
          "LI_Q",
          "LI_PCD",
          "LI_EP",
          "AC"
        ]
      }
    ],
    "regraDoMomentoDoRemanejamento": {
      "codigo": "REMANEJAMENTO_NA_HORA",
      "versao": "v1"
    }
  }
""";

    internal static JsonObject Criar() => JsonNode.Parse(Documento)!.AsObject();

    internal static async Task ConferirAnaliseAsync(HttpClient cliente, Guid processo, JsonObject configuracao)
    {
        (_, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.analise-da-retificacao.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, conteudo);
        JsonNode.Parse(conteudo)!["errors"]!.AsArray().Should().BeEmpty();
    }

    internal static async Task ConferirExportacoesAsync(HttpClient cliente, Guid processo, int numeroAnterior, JsonObject anterior, JsonObject enviado)
    {
        (JsonObject vigente, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(ComparacaoDeDocumentos.SemRotulos(vigente["preenchimentoDasVagas"], ignorarHash: true), ComparacaoDeDocumentos.SemRotulos(enviado["preenchimentoDasVagas"], ignorarHash: true))
            .Should().BeTrue();
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, numeroAnterior);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, conteudo);
        JsonObject exportada = JsonNode.Parse(conteudo)!.AsObject();
        exportada["preenchimentoDasVagas"].Should().BeNull();
        JsonNode.DeepEquals(ComparacaoDeDocumentos.SemRotulos(exportada["ordemDeRemanejamento"], ignorarHash: true), ComparacaoDeDocumentos.SemRotulos(anterior["ordemDeRemanejamento"], ignorarHash: true))
            .Should().BeTrue();
    }
}
