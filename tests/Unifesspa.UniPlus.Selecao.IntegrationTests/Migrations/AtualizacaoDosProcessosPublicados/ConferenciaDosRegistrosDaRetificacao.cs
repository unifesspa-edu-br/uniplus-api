namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

using AwesomeAssertions;

internal static class ConferenciaDosRegistrosDaRetificacao
{
    internal static async Task<string[]> LerAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo)
    {
        List<string> registros = [];
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT 'situacao:' || situacao || ':' || count(*) FROM selecao.inscricoes WHERE processo_seletivo_id = '{processo}' GROUP BY situacao ORDER BY 1"));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT 'inscricoes:' || i.id::text || ':' || md5(to_jsonb(i)::text) FROM selecao.inscricoes i WHERE processo_seletivo_id = '{processo}' ORDER BY 1"));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT 'comprovantes_inscricao:' || c.id::text || ':' || md5(to_jsonb(c)::text) FROM selecao.comprovantes_inscricao c JOIN selecao.inscricoes i ON i.id = c.inscricao_id WHERE i.processo_seletivo_id = '{processo}' ORDER BY 1"));
        return [.. registros];
    }

    internal static async Task ConferirAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo, string[] anteriores)
    {
        anteriores.Should().NotBeEmpty();
        (await LerAsync(apoio, processo)).Should().Equal(anteriores);
    }
    internal static async Task<string[]> LerHistoricoAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo)
    {
        List<string> registros = [];
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT {Registro("bancas", "b.id::text", "b")} FROM selecao.bancas b WHERE processo_seletivo_id = '{processo}' ORDER BY id"));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT (({Registro("motivos_de_decisao_do_processo", "m.id::text", "m")})::jsonb || jsonb_build_object('fase', coalesce((SELECT f.codigo FROM configuracao.tipos_de_fase f WHERE f.id = m.tipo_fase_origem_id), (SELECT e.fase_codigo FROM selecao.etapas_processo e WHERE e.id = m.etapa_processo_id)), 'etapa', (SELECT e.chave_local FROM selecao.etapas_processo e WHERE e.id = m.etapa_processo_id)))::text FROM selecao.motivos_de_decisao_do_processo m WHERE processo_seletivo_id = '{processo}' ORDER BY id"));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT (({Registro("bancas_requeridas", "r.id::text", "r")})::jsonb || jsonb_build_object('fase', f.codigo))::text FROM selecao.bancas_requeridas r JOIN selecao.fases_cronograma f ON f.id = r.fase_cronograma_id WHERE r.processo_seletivo_id = '{processo}' ORDER BY r.id"));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT (({Registro("bancas_da_etapa", "r.id::text", "r")})::jsonb || jsonb_build_object('fase', e.fase_codigo, 'etapa', e.chave_local))::text FROM selecao.bancas_da_etapa r JOIN selecao.etapas_processo e ON e.id = r.etapa_processo_id WHERE r.processo_seletivo_id = '{processo}' ORDER BY r.id"));
        registros.AddRange(await LerHistoricoVinculadoAsync(apoio, processo));
        registros.AddRange(await ConferenciaDasLinhasDasBancas.LerOutrasAsync(apoio, processo));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT {Registro("termos_assinados_da_banca", "t.id::text", "t")} FROM selecao.termos_assinados_da_banca t JOIN selecao.designacoes_na_banca d ON d.id = t.designacao_id JOIN selecao.bancas b ON b.id = d.banca_id WHERE b.processo_seletivo_id = '{processo}' ORDER BY t.id"));
        registros.AddRange(await apoio.Banco.LerStringsAsync($"SELECT {Registro("portarias_de_designacao", "p.id::text", "p")} FROM selecao.portarias_de_designacao p WHERE EXISTS (SELECT 1 FROM selecao.designacoes_na_banca d JOIN selecao.bancas b ON b.id = d.banca_id WHERE d.portaria_id = p.id AND b.processo_seletivo_id = '{processo}') ORDER BY p.id"));
        return [.. registros];
    }

    private static async Task<string[]> LerHistoricoVinculadoAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo)
    {
        string[] tabelas = ["designacoes_na_banca", "substituicoes_na_banca", "modalidades_da_banca",
            "itens_de_conferencia_da_banca", "decisoes_da_homologacao", "decisoes_do_conflito_do_inep",
            "geracoes_de_envio_ao_inep", "publicacoes_com_contexto", "bancas_da_publicacao_da_fase",
            "bancas_da_publicacao_da_etapa"];
        List<string> registros = [];
        foreach (string tabela in tabelas)
            registros.AddRange(await LerVinculadosAsync(apoio, processo, tabela));
        return [.. registros];
    }

    private static Task<string[]> LerVinculadosAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo, string tabela)
    {
        string identidade = tabela switch
        {
            "modalidades_da_banca" => "r.banca_id::text || ':' || md5(r.modalidade_codigo)",
            "publicacoes_com_contexto" => "r.ato_id::text",
            "bancas_da_publicacao_da_fase" or "bancas_da_publicacao_da_etapa" =>
                "r.publicacao_prevista_id::text || ':' || md5(r.banca_chave)",
            _ => "r.id::text",
        };
        return apoio.Banco.LerStringsAsync($"SELECT {Registro(tabela, identidade, "r")} FROM selecao.{tabela} r JOIN selecao.bancas b ON b.id = r.banca_id WHERE b.processo_seletivo_id = '{processo}' ORDER BY 1");
    }

    private static string Registro(string tabela, string identidade, string alias) =>
        $"jsonb_build_object('tabela', '{tabela}', 'id', {identidade}, 'resumo', md5(to_jsonb({alias})::text), 'colunas', to_jsonb({alias}))::text";

    internal static async Task ConferirHistoricoAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo, string[] anteriores, JsonObject documento)
    {
        string[] atuais = await LerHistoricoAsync(apoio, processo);
        Dictionary<string, JsonObject> registros = atuais.Select(LerRegistro).ToDictionary(Identidade);
        List<string> divergencias = [];
        HashSet<string> esperadas = ConferirAlteracoesEsperadas(anteriores.Select(LerRegistro).ToArray(), registros);
        foreach (string anterior in anteriores)
            if (!esperadas.Contains(Identidade(LerRegistro(anterior))))
                ConferirRegistro(LerRegistro(anterior), registros, divergencias);
        ConferirNovos(anteriores.Select(LerRegistro).ToArray(), registros, documento, divergencias);
        if (divergencias.Count > 0)
            throw new Xunit.Sdk.XunitException("Divergências nos registros históricos:\n" + string.Join("\n", divergencias));
    }

    private static HashSet<string> ConferirAlteracoesEsperadas(JsonObject[] anteriores, Dictionary<string, JsonObject> atuais)
    {
        HashSet<string> conferidas = [];
        ConferirRetirada(anteriores, atuais, conferidas, "HOMOLOGACAO_INSCRICOES", "BANCA_HOMOLOGACAO_INSCRICOES");
        ConferirRetirada(anteriores, atuais, conferidas, "CLASSIFICACAO", "BANCA_IMPORTACAO_NOTAS_INEP");
        JsonObject recurso = BancaDaFase(anteriores, "RESULTADO_FINAL", "BANCA_ANALISE_RECURSOS");
        ConferirMudanca(anteriores, atuais, conferidas, $"bancas:{recurso["id"]}", "filtro_de_modalidades_declarado", "true");
        JsonObject motivo = anteriores.Single(r => r["tabela"]!.ToString() == "motivos_de_decisao_do_processo"
            && r["fase"]?.ToString() == "HOMOLOGACAO_INSCRICOES" && r["colunas"]!["tipo"]?.ToString() == "HOMOLOGACAO_DAS_INSCRICOES");
        ConferirMudanca(anteriores, atuais, conferidas, Identidade(motivo), "versao_do_edital_de_saida", "2", "updated_at", "updated_by");
        return conferidas;
    }

    private static JsonObject BancaDaFase(JsonObject[] registros, string fase, string tipo) =>
        registros.Single(r => r["tabela"]!.ToString() == "bancas_requeridas" && r["fase"]?.ToString() == fase
            && r["colunas"]!["codigo"]?.ToString() == tipo);

    private static void ConferirRetirada(JsonObject[] anteriores, Dictionary<string, JsonObject> atuais,
        HashSet<string> conferidas, string fase, string tipo)
    {
        JsonObject banca = BancaDaFase(anteriores, fase, tipo);
        string identidade = Identidade(banca);
        atuais.Should().NotContainKey(identidade);
        conferidas.Add(identidade).Should().BeTrue();
        ConferirMudanca(anteriores, atuais, conferidas, $"bancas:{banca["id"]}", "retirada_na_versao", "2");
    }

    private static void ConferirMudanca(JsonObject[] anteriores, Dictionary<string, JsonObject> atuais,
        HashSet<string> conferidas, string identidade, string coluna, string valor, params string[] auditoria)
    {
        JsonObject registroAnterior = anteriores.Single(r => Identidade(r) == identidade);
        JsonObject anterior = registroAnterior["colunas"]!.AsObject();
        atuais.Should().ContainKey(identidade);
        JsonObject atual = atuais[identidade]["colunas"]!.AsObject();
        (registroAnterior["fase"]?.ToString() == atuais[identidade]["fase"]?.ToString()).Should().BeTrue();
        if (coluna == "filtro_de_modalidades_declarado")
            anterior[coluna]!.ToJsonString().Should().Be("false");
        else
            anterior[coluna].Should().BeNull();
        atual[coluna]!.ToJsonString().Should().Be(valor);
        ColunasDiferentes(anterior, atual).Should().BeEquivalentTo(auditoria.Append(coluna));
        conferidas.Add(identidade).Should().BeTrue();
    }

    private static JsonObject LerRegistro(string registro) => JsonNode.Parse(registro)!.AsObject();

    private static string Identidade(JsonObject registro) => $"{registro["tabela"]}:{registro["id"]}";

    private static void ConferirRegistro(JsonObject anterior, Dictionary<string, JsonObject> atuais, List<string> divergencias)
    {
        string identidade = Identidade(anterior);
        if (!atuais.TryGetValue(identidade, out JsonObject? atual))
        {
            divergencias.Add($"{identidade}: linha removida");
            return;
        }
        if (anterior["fase"]?.ToString() != atual["fase"]?.ToString())
            divergencias.Add($"{identidade}: fase alterada");
        if (anterior["resumo"]!.ToString() == atual["resumo"]!.ToString()) return;
        string[] colunas = ColunasDiferentes(anterior["colunas"]!.AsObject(), atual["colunas"]!.AsObject());
        divergencias.Add($"{identidade}: colunas alteradas: {string.Join(", ", colunas)}");
    }

    private static void ConferirNovos(JsonObject[] anteriores, Dictionary<string, JsonObject> atuais,
        JsonObject documento, List<string> divergencias)
    {
        HashSet<string> chavesAnteriores = anteriores.Select(Identidade).ToHashSet(StringComparer.Ordinal);
        JsonObject[] novos = atuais.Values.Where(r => !chavesAnteriores.Contains(Identidade(r))).ToArray();
        ConferirBancasNovas(anteriores, novos, documento);
        ConferenciaDasLinhasDasBancas.Conferir(anteriores, atuais.Values.ToArray(), novos, documento);
        foreach (JsonObject novo in novos)
            if (!NovoDeclarado(novo))
                divergencias.Add($"{Identidade(novo)}: linha nova não declarada");
    }

    private static bool NovoDeclarado(JsonObject registro)
    {
        string tabela = registro["tabela"]!.ToString();
        return tabela switch
        {
            "bancas" or "bancas_requeridas" or "bancas_da_etapa" or "itens_de_conferencia_da_banca"
                or "modalidades_da_banca" or "motivos_de_decisao_do_processo" => true,
            _ => false,
        };
    }

    private static void ConferirBancasNovas(JsonObject[] anteriores, JsonObject[] novos, JsonObject documento)
    {
        HashSet<string> chaves = anteriores.Where(r => r["tabela"]!.ToString() is "bancas_requeridas" or "bancas_da_etapa")
            .Select(DescricaoDaBancaGravada).ToHashSet(StringComparer.Ordinal);
        string[] esperadas = BancasDeclaradas(documento)
            .Select(b => $"{b.Lugar}:{b.Fase}:{b.Etapa}:{b.Tipo}:{b.Chave}").Where(b => !chaves.Contains(b)).ToArray();
        JsonObject[] declaracoes = novos.Where(r => r["tabela"]!.ToString() is "bancas_requeridas" or "bancas_da_etapa").ToArray();
        string[] gravadas = declaracoes.Select(DescricaoDaBancaGravada).ToArray();
        gravadas.Should().BeEquivalentTo(esperadas);
        JsonObject[] bancas = novos.Where(r => r["tabela"]!.ToString() == "bancas").ToArray();
        bancas.Select(b => DescricaoDaIdentidade(b, declaracoes))
            .Should().BeEquivalentTo(declaracoes.Select(DescricaoDaBancaGravada));
    }

    private static string DescricaoDaIdentidade(JsonObject banca, JsonObject[] declaracoes)
    {
        JsonObject? declaracao = declaracoes.SingleOrDefault(d => d["id"]!.ToString() == banca["id"]!.ToString());
        return declaracao is null ? $"banca sem declaração: {banca["colunas"]!["chave_local"]}" : DescricaoDaBancaGravada(declaracao);
    }

    private static IEnumerable<(string Lugar, string Fase, string Etapa, string Tipo, string Chave)> BancasDeclaradas(JsonObject documento)
    {
        foreach (JsonNode? fase in documento["cronograma"]!["fases"]!.AsArray())
            foreach (JsonNode? banca in fase!["bancasRequeridas"] as JsonArray ?? [])
                yield return ("fase", fase["tipoFaseCodigo"]!.ToString(), "", banca!["tipoBancaCodigo"]!.ToString(), banca["chave"]!.ToString());
        foreach (JsonNode? etapa in documento["etapas"]!.AsArray())
        {
            string fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.ToString() == etapa!["faseChave"]!.ToString())!["tipoFaseCodigo"]!.ToString();
            foreach (JsonNode? banca in etapa!["bancas"] as JsonArray ?? [])
                yield return ("etapa", fase, etapa["chave"]!.ToString(), banca!["tipoBancaCodigo"]!.ToString(), banca["chave"]!.ToString());
        }
    }

    private static string DescricaoDaBancaGravada(JsonObject registro)
    {
        string lugar = registro["tabela"]!.ToString() == "bancas_requeridas" ? "fase" : "etapa";
        return $"{lugar}:{registro["fase"]}:{registro["etapa"]}:{registro["colunas"]!["codigo"]}:{registro["colunas"]!["chave_local"]}";
    }

    private static string[] ColunasDiferentes(JsonObject anteriores, JsonObject atuais) =>
        [.. anteriores.Select(par => par.Key).Union(atuais.Select(par => par.Key))
            .Where(nome => !anteriores.ContainsKey(nome) || !atuais.ContainsKey(nome)
                || anteriores[nome]?.ToJsonString() != atuais[nome]?.ToJsonString())
            .Order(StringComparer.Ordinal)];
}
