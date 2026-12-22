namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

internal static class ConferenciaDasListasEDasCondicoesDasBancas
{
    private static readonly string[] TabelasNovas =
    [
        "bancas_da_publicacao_da_fase", "bancas_da_publicacao_da_etapa",
        "itens_de_conferencia_da_banca", "modalidades_da_banca",
        "condicoes_do_item_da_banca", "valores_da_condicao_do_item",
    ];

    private static readonly string[] RestricoesAdiadas =
    [
        "selecao.bancas_da_publicacao_da_fase.uq_bancas_da_publicacao_da_fase_posicao",
        "selecao.bancas_da_publicacao_da_etapa.uq_bancas_da_publicacao_da_etapa_posicao",
        "selecao.bancas_da_publicacao_da_fase.ux_bancas_da_publicacao_da_fase_banca",
        "selecao.bancas_da_publicacao_da_etapa.ux_bancas_da_publicacao_da_etapa_banca",
        "selecao.modalidades_da_banca.uq_modalidades_da_banca_origem",
        "selecao.modalidades_da_banca.uq_modalidades_da_banca_posicao",
        "selecao.itens_de_conferencia_da_banca.uq_itens_de_conferencia_da_banca_posicao",
        "selecao.itens_de_conferencia_da_banca.uq_itens_de_conferencia_da_banca_chave",
        "selecao.condicoes_do_item_da_banca.uq_condicoes_do_item_da_banca_posicao",
        "selecao.valores_da_condicao_do_item.uq_valores_da_condicao_do_item_posicao",
    ];

    private static readonly string[] RestricoesDeVerificacao =
    [
        "selecao.bancas_da_publicacao_da_etapa.ck_bancas_da_publicacao_da_etapa_posicao",
        "selecao.bancas_da_publicacao_da_fase.ck_bancas_da_publicacao_da_fase_posicao",
        "selecao.itens_de_conferencia_da_banca.ck_itens_de_conferencia_da_banca_posicao",
        "selecao.modalidades_da_banca.ck_modalidades_da_banca_origem_id",
        "selecao.modalidades_da_banca.ck_modalidades_da_banca_posicao",
        "selecao.condicoes_do_item_da_banca.ck_condicoes_do_item_da_banca_alternativa",
        "selecao.condicoes_do_item_da_banca.ck_condicoes_do_item_da_banca_posicao",
        "selecao.condicoes_do_item_da_banca.ck_condicoes_do_item_da_banca_valor",
        "selecao.valores_da_condicao_do_item.ck_valores_da_condicao_do_item_posicao",
        "configuracao.tipos_etapa.ck_tipos_etapa_carater_admitido",
        "configuracao.tipos_de_banca.ck_tipos_de_banca_codigo_do_vocabulario",
        "configuracao.tipos_de_banca.ck_tipos_de_banca_conferencia_sem_decisoes_e_marcas",
        "configuracao.tipos_de_banca.ck_tipos_de_banca_papel",
        "selecao.recursos_configurados_da_fase.ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso",
        "selecao.recursos_configurados_da_etapa.ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso",
        "selecao.publicacoes_previstas_da_fase.ck_publicacoes_previstas_da_fase_banca_resolvida",
        "selecao.publicacoes_previstas_da_etapa.ck_publicacoes_previstas_da_etapa_banca_resolvida",
        "selecao.etapas_processo.ck_etapas_processo_carater_valido",
        "selecao.etapas_processo.ck_etapas_processo_conferencia_admitida_pelo_tipo",
        "selecao.etapas_processo.ck_etapas_processo_conferencia_sem_peso_nota_e_periodo",
        "selecao.etapas_processo.ck_etapas_processo_regra_de_divisao_de_votos_valida",
        "selecao.etapas_processo.ck_etapas_processo_uma_so_produtora_de_dados",
        "selecao.bancas_requeridas.ck_bancas_requeridas_composicao_de_integrantes",
        "selecao.bancas_requeridas.ck_bancas_requeridas_criterio_atribuicao_do_recurso",
        "selecao.bancas_requeridas.ck_bancas_requeridas_faixa_sem_votacao",
        "selecao.bancas_requeridas.ck_bancas_requeridas_forma_da_sessao",
        "selecao.bancas_requeridas.ck_bancas_requeridas_forma_de_atribuicao",
        "selecao.bancas_requeridas.ck_bancas_requeridas_limite_de_cadastros_por_avaliador",
        "selecao.bancas_requeridas.ck_bancas_requeridas_limites_de_integrantes",
        "selecao.bancas_requeridas.ck_bancas_requeridas_tipo_documento_do_termo",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_composicao_de_integrantes",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_criterio_atribuicao_do_recurso",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_faixa_sem_votacao",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_forma_da_sessao",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_forma_de_atribuicao",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_limite_de_cadastros_por_avaliador",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_limites_de_integrantes",
        "selecao.bancas_da_etapa.ck_bancas_da_etapa_tipo_documento_do_termo",
    ];

    internal static async Task ConferirEstruturaEVazioAsync(BancoParadoNaMigrationAnterior banco)
    {
        await ConferirTabelasVaziasAsync(banco);
        await ConferirColunasObrigatoriasAsync(banco);
        await ConferirRestricoesAsync(banco);
    }

    private static async Task ConferirTabelasVaziasAsync(BancoParadoNaMigrationAnterior banco)
    {
        foreach (string tabela in TabelasNovas)
            (await banco.ContarAsync($"SELECT count(*) FROM selecao.{tabela}")).Should().Be(0, $"a tabela {tabela} deve estar vazia");
    }

    private static async Task ConferirColunasObrigatoriasAsync(BancoParadoNaMigrationAnterior banco)
    {
        string[] colunas = await banco.LerStringsAsync("""
            SELECT table_schema || '.' || table_name || '.' || column_name
            FROM information_schema.columns WHERE is_nullable = 'NO' AND data_type = 'boolean'
            """);
        colunas.Should().Contain("selecao.bancas.filtro_de_modalidades_declarado");
        colunas.Should().Contain("configuracao.tipos_etapa.admite_conferencia");
        colunas.Should().Contain("selecao.etapas_processo.tipo_etapa_admite_conferencia");
        (await banco.ContarAsync("SELECT count(*) FROM selecao.bancas WHERE filtro_de_modalidades_declarado IS DISTINCT FROM false")).Should().Be(0);
        (await banco.ContarAsync("SELECT count(*) FROM configuracao.tipos_etapa WHERE admite_conferencia IS DISTINCT FROM false")).Should().Be(0);
        (await banco.ContarAsync("SELECT count(*) FROM selecao.etapas_processo WHERE tipo_etapa_admite_conferencia IS DISTINCT FROM false")).Should().Be(0);
    }

    private static async Task ConferirRestricoesAsync(BancoParadoNaMigrationAnterior banco)
    {
        string[] adiadas = await LerRestricoesAsync(banco, "restricao.contype = 'u' AND restricao.condeferrable");
        string[] validadas = await LerRestricoesAsync(banco, "restricao.contype = 'c' AND restricao.convalidated");
        RestricoesAdiadas.Should().BeSubsetOf(adiadas);
        RestricoesDeVerificacao.Should().BeSubsetOf(validadas);
    }

    private static Task<string[]> LerRestricoesAsync(BancoParadoNaMigrationAnterior banco, string condicao) =>
        banco.LerStringsAsync($"""
            SELECT esquema.nspname || '.' || tabela.relname || '.' || restricao.conname
            FROM pg_catalog.pg_constraint restricao
            JOIN pg_catalog.pg_class tabela ON tabela.oid = restricao.conrelid
            JOIN pg_catalog.pg_namespace esquema ON esquema.oid = tabela.relnamespace
            WHERE {condicao}
            ORDER BY 1
            """);
}
