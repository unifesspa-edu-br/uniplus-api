namespace Unifesspa.UniPlus.Selecao.IntegrationTests;

using Npgsql;

using NpgsqlTypes;

internal static class ConferenciaDeIdentidadesDasBancas
{
    // A banca que a unidade cadastra não tem declaração, e por isso não entra na comparação.
    private const string Divergencias = """
        WITH declaracoes AS (
            SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_requeridas
            UNION ALL SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_da_etapa
        ), diferencas AS (
            (SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas WHERE banca_de_origem_id IS NULL EXCEPT ALL SELECT * FROM declaracoes)
            UNION ALL
            (SELECT * FROM declaracoes EXCEPT ALL SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas WHERE banca_de_origem_id IS NULL)
        ) SELECT count(*) FROM diferencas WHERE (@processo IS NULL OR processo_seletivo_id = @processo)
        """;

    internal static async Task<long> ContarAsync(NpgsqlConnection conexao, Guid? processo = null)
    {
        await using NpgsqlCommand comando = new(Divergencias, conexao);
        comando.Parameters.AddWithValue("processo", NpgsqlDbType.Uuid, (object?)processo ?? DBNull.Value);
        return (long)(await comando.ExecuteScalarAsync())!;
    }
}
