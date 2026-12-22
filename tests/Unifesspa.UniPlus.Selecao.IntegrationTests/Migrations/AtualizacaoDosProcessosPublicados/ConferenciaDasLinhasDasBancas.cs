namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

using AwesomeAssertions;

internal static class ConferenciaDasLinhasDasBancas
{
    internal static async Task<string[]> LerOutrasAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo)
    {
        List<string> registros = [];
        registros.AddRange(await LerAsync(apoio, processo, "categorias_julgadas", "r.banca_requerida_id", "JOIN selecao.bancas b ON b.id = r.banca_requerida_id"));
        registros.AddRange(await LerAsync(apoio, processo, "condicoes_do_item_da_banca", "i.banca_id", "JOIN selecao.itens_de_conferencia_da_banca i ON i.id = r.item_id JOIN selecao.bancas b ON b.id = i.banca_id"));
        registros.AddRange(await LerAsync(apoio, processo, "valores_da_condicao_do_item", "i.banca_id", "JOIN selecao.condicoes_do_item_da_banca c ON c.id = r.condicao_id JOIN selecao.itens_de_conferencia_da_banca i ON i.id = c.item_id JOIN selecao.bancas b ON b.id = i.banca_id"));
        return [.. registros];
    }

    private static Task<string[]> LerAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo, string tabela, string banca, string ligacoes) =>
        apoio.Banco.LerStringsAsync($"SELECT jsonb_build_object('tabela', '{tabela}', 'id', r.id::text, 'resumo', md5(to_jsonb(r)::text), 'colunas', to_jsonb(r), 'banca', {banca}::text)::text FROM selecao.{tabela} r {ligacoes} WHERE b.processo_seletivo_id = '{processo}' ORDER BY r.id");

    internal static void Conferir(JsonObject[] anteriores, JsonObject[] atuais, JsonObject[] novos, JsonObject documento)
    {
        ConferirItens(anteriores, atuais, novos, documento, "itens_de_conferencia_da_banca", "itensDeConferencia", "chave_local");
        ConferirItens(anteriores, atuais, novos, documento, "modalidades_da_banca", "modalidadesDaConvocacao", "modalidade_codigo");
        string[] esperados = documento["motivosDeDecisao"]!.AsArray().Select(m => MotivoDeclarado(documento, m!)).ToArray();
        string[] antigos = Motivos(anteriores);
        Motivos(novos).Should().BeEquivalentTo(esperados.Except(antigos, StringComparer.Ordinal), "os motivos novos devem corresponder ao documento");
    }

    private static string[] Motivos(IEnumerable<JsonObject> registros) =>
        [.. registros.Where(r => r["tabela"]!.ToString() == "motivos_de_decisao_do_processo")
            .Select(r => $"{r["fase"]}:{r["etapa"]}:{r["colunas"]!["tipo"]}:{r["colunas"]!["codigo"]}")];

    private static string MotivoDeclarado(JsonObject documento, JsonNode motivo)
    {
        string? etapaChave = motivo["etapaChave"]?.ToString();
        JsonNode? etapa = etapaChave is null ? null : documento["etapas"]!.AsArray().Single(e => e!["chave"]!.ToString() == etapaChave);
        string faseChave = (etapa?["faseChave"] ?? motivo["faseChave"])!.ToString();
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.ToString() == faseChave)!;
        return $"{fase["tipoFaseCodigo"]}:{etapaChave}:{motivo["tipoDeDecisaoCodigo"]}:{motivo["codigo"]}";
    }

    private static void ConferirItens(JsonObject[] anteriores, JsonObject[] atuais, JsonObject[] novos,
        JsonObject documento, string tabela, string propriedade, string coluna)
    {
        string[] esperados = Declarados(documento, propriedade).ToArray();
        string[] antigos = Descrever(anteriores, anteriores, tabela, coluna);
        string[] gravados = Descrever(novos, atuais, tabela, coluna);
        gravados.Should().BeEquivalentTo(esperados.Except(antigos, StringComparer.Ordinal), $"as linhas de {tabela} devem corresponder ao documento");
    }

    private static string[] Descrever(IEnumerable<JsonObject> registros, JsonObject[] bancas, string tabela, string coluna) =>
        [.. registros.Where(r => r["tabela"]!.ToString() == tabela).Select(r => $"{DescricaoDaBanca(bancas, r["colunas"]!["banca_id"]!.ToString())}:{r["colunas"]![coluna]}")];

    private static string DescricaoDaBanca(JsonObject[] registros, string id)
    {
        JsonObject? banca = registros.SingleOrDefault(r => (r["tabela"]!.ToString() is "bancas_requeridas" or "bancas_da_etapa") && r["id"]!.ToString() == id);
        string lugar = banca?["tabela"]?.ToString() == "bancas_requeridas" ? "fase" : "etapa";
        return banca is null ? $"banca sem declaração {id}" : $"{lugar}:{banca["fase"]}:{banca["etapa"]}:{banca["colunas"]!["codigo"]}:{banca["colunas"]!["chave_local"]}";
    }

    private static IEnumerable<string> Declarados(JsonObject documento, string propriedade)
    {
        foreach (JsonNode? fase in documento["cronograma"]!["fases"]!.AsArray())
            foreach (string item in Itens(fase!["bancasRequeridas"] as JsonArray, fase["tipoFaseCodigo"]!.ToString(), "", propriedade))
                yield return $"fase:{item}";
        foreach (JsonNode? etapa in documento["etapas"]!.AsArray())
        {
            string fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.ToString() == etapa!["faseChave"]!.ToString())!["tipoFaseCodigo"]!.ToString();
            foreach (string item in Itens(etapa!["bancas"] as JsonArray, fase, etapa["chave"]!.ToString(), propriedade))
                yield return $"etapa:{item}";
        }
    }

    private static IEnumerable<string> Itens(JsonArray? bancas, string fase, string etapa, string propriedade)
    {
        foreach (JsonNode? banca in bancas ?? [])
            foreach (JsonNode? item in banca![propriedade] as JsonArray ?? [])
                yield return $"{fase}:{etapa}:{banca["tipoBancaCodigo"]}:{banca["chave"]}:{(item is JsonObject objeto ? objeto["chave"] : item)}";
    }
}
