namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal static class ConferenciaDasVersoesPublicadas
{
    internal static Task<string[]> LerVersaoAnteriorAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo) =>
        apoio.Banco.LerStringsAsync($"SELECT encode(bytes_da_configuracao, 'hex') || ':' || hash_configuracao FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{processo}' AND numero_versao = 1");

    internal static async Task ConferirAsync(ApoioDaAtualizacaoDosProcessos apoio, HttpClient cliente, Guid processo,
        JsonObject enviado, JsonObject anterior, string etag, string[] dadosAnteriores)
    {
        (await LerVersaoAnteriorAsync(apoio, processo)).Should().Equal(dadosAnteriores);
        using HttpResponseMessage primeira = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, 1);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK);
        primeira.Headers.ETag!.Tag.Should().Be(etag);
        JsonNode.DeepEquals(anterior, JsonNode.Parse(await primeira.Content.ReadAsStringAsync())).Should().BeTrue();
        await ConferirLeiturasAsync(cliente, processo);
        await ConferirExportacaoAsync(cliente, processo, enviado, anterior, null);
        await ConferirExportacaoAsync(cliente, processo, enviado, anterior, 2);
    }

    private static async Task ConferirExportacaoAsync(HttpClient cliente, Guid processo, JsonObject enviado, JsonObject anterior, int? versao)
    {
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, versao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonObject exportado = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        ConferirPreenchimento(exportado, enviado, anterior);
        string? divergencia = ComparacaoDaConfiguracaoExportada.Divergencia(enviado, exportado);
        divergencia.Should().BeNull($"a configuração exportada deve corresponder ao documento enviado; caminho {divergencia}");
    }
    private static async Task ConferirLeiturasAsync(HttpClient cliente, Guid processo)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo}";
        (string Caminho, string Recurso)[] caminhos = [("/api/selecao/processos-seletivos", "processo-seletivo"),
            (rota, "processo-seletivo"), (rota + "/snapshot-vigente", "snapshot-vigente-processo-seletivo"),
            (rota + "/andamento-fases", "andamento-fases-do-processo")];
        foreach ((string caminho, string recurso) in caminhos)
        {
            using HttpRequestMessage pedido = PedidoDaPersona.CriarParaAdministrador(HttpMethod.Get, caminho, recurso);
            using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
            if (resposta.StatusCode != HttpStatusCode.OK)
                throw new Xunit.Sdk.XunitException($"Rota: {caminho}; {await DiagnosticoAsync(resposta)}");
        }
    }

    private static async Task<string> DiagnosticoAsync(HttpResponseMessage resposta)
    {
        string texto = await resposta.Content.ReadAsStringAsync();
        JsonObject? corpo;
        try { corpo = JsonNode.Parse(texto) as JsonObject; }
        catch (System.Text.Json.JsonException) { corpo = null; }
        JsonArray erros = corpo?["errors"] as JsonArray ?? [];
        string detalhes = string.Join(", ", erros.Select(erro => $"({erro?["code"]}, {erro?["field"]})"));
        return $"HTTP {(int)resposta.StatusCode}; code: {corpo?["code"]}; errors: {detalhes}";
    }

    private static void ConferirPreenchimento(JsonObject exportado, JsonObject enviado, JsonObject anterior)
    {
        JsonNode preenchimento = exportado["preenchimentoDasVagas"]!;
        preenchimento["ordemDeOcupacao"]!.AsArray().Last()!.GetValue<string>().Should().Be("AC_PCD");
        preenchimento["regraDeOcupacao"]!["versao"]!.GetValue<string>().Should().Be("v2");
        JsonNode momento = enviado["preenchimentoDasVagas"]!["regraDoMomentoDoRemanejamento"]!;
        preenchimento["regraDoMomentoDoRemanejamento"]!["codigo"]!.GetValue<string>().Should().Be(momento["codigo"]!.GetValue<string>());
        preenchimento["regraDoMomentoDoRemanejamento"]!["versao"]!.GetValue<string>().Should().Be(momento["versao"]!.GetValue<string>());
        // AC_PCD não existe na versão anterior; sua linha vem da regra do quadro.
        JsonObject esperado = TrocaDoRemanejamentoNoRetrato.CriarPreenchimento(anterior["ordemDeRemanejamento"]!.AsObject());
        ConferirQuadro(esperado["quadroDeRemanejamento"]!.AsArray(),
            preenchimento["quadroDeRemanejamento"]!.AsArray());
    }

    private static void ConferirQuadro(JsonArray anterior, JsonArray atual)
    {
        atual.Count.Should().Be(anterior.Count);
        foreach (JsonNode? linha in anterior)
        {
            JsonNode?[] encontradas = atual.Where(item => JsonNode.DeepEquals(item?["modalidadeCodigo"], linha?["modalidadeCodigo"])).ToArray();
            encontradas.Should().ContainSingle();
            JsonNode.DeepEquals(linha?["destinos"], encontradas[0]?["destinos"]).Should().BeTrue();
        }
        JsonNode linhaAcPcd = atual.Single(item => item!["modalidadeCodigo"]!.GetValue<string>() == "AC_PCD")!;
        linhaAcPcd["destinos"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal("AC");
    }

}
