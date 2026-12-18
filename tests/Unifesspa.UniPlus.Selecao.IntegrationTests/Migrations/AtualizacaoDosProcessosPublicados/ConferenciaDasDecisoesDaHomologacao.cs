namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

internal static class ConferenciaDasDecisoesDaHomologacao
{
    private static readonly string[] Colunas =
    [
        "id", "processo_seletivo_id", "versao_configuracao_id", "banca_id", "inscricao_id",
        "item_do_edital", "ciclo_do_item", "resultado", "motivo_id", "texto_complementar_cifrado",
        "decidido_por_conta", "decidido_por_nome", "decidido_em", "substitui_id",
    ];

    internal static async Task ConferirEstruturaEVazioAsync(BancoParadoNaMigrationAnterior banco)
    {
        (await banco.ContarAsync("SELECT count(*) FROM selecao.decisoes_da_homologacao")).Should().Be(0);
        (await banco.LerStringsAsync("""
            SELECT column_name FROM information_schema.columns
            WHERE table_schema = 'selecao' AND table_name = 'decisoes_da_homologacao' ORDER BY ordinal_position
            """)).Should().Equal(Colunas);
        await ConferirGatilhoAsync(banco);
    }

    private static async Task ConferirGatilhoAsync(BancoParadoNaMigrationAnterior banco)
    {
        string[] definicoes = await banco.LerStringsAsync("""
            SELECT pg_get_triggerdef(t.oid) FROM pg_trigger t
            WHERE t.tgrelid = 'selecao.decisoes_da_homologacao'::regclass AND NOT t.tgisinternal
              AND t.tgenabled IN ('O', 'A') AND t.tgname = 'trg_decisoes_da_homologacao_somente_insercao'
            """);
        definicoes.Should().ContainSingle();
        definicoes[0].Should().Contain("BEFORE DELETE OR UPDATE").And.Contain("FOR EACH ROW")
            .And.Contain("selecao.fn_proteger_historico_da_inscricao()");
        await ConferirRecusasAsync(banco, definicoes[0]);
    }

    private static async Task ConferirRecusasAsync(BancoParadoNaMigrationAnterior banco, string definicao)
    {
        await using NpgsqlConnection conexao = new(banco.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand preparar = new("CREATE TEMP TABLE prova_decisoes (id integer); INSERT INTO prova_decisoes VALUES (1)", conexao);
        await preparar.ExecuteNonQueryAsync();
        await using NpgsqlCommand gatilho = new(definicao.Replace("selecao.decisoes_da_homologacao", "prova_decisoes", StringComparison.Ordinal), conexao);
        await gatilho.ExecuteNonQueryAsync();
        await ConferirRecusaAsync(conexao, "UPDATE prova_decisoes SET id = 2");
        await ConferirRecusaAsync(conexao, "DELETE FROM prova_decisoes");
    }

    private static async Task ConferirRecusaAsync(NpgsqlConnection conexao, string sql)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be("23514");
    }
}
