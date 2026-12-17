namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Xunit.Abstractions;

public sealed class CatalogoDoProcessoSeletivoTests(ProcessoSeletivoDbFixture fixture, ITestOutputHelper saida)
    : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Catalogo_ChavesEstrangeirasDoProcesso_ReferenciamSomenteAChavePrimaria()
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await ListarIndicesAsync(conexao);
        await ListarReferenciasAsync(conexao);
        await ConferirReferenciasAsync(conexao);
    }

    private async Task ListarIndicesAsync(NpgsqlConnection conexao)
    {
        const string consulta = """
            SELECT pg_get_indexdef(indexrelid) FROM pg_index
            WHERE indrelid = 'selecao.processos_seletivos'::regclass AND indisunique ORDER BY 1
            """;
        foreach (string indice in await LerLinhasAsync(conexao, consulta))
        {
            saida.WriteLine(indice);
        }
    }

    private static async Task ConferirReferenciasAsync(NpgsqlConnection conexao)
    {
        // O identificador legível é imutável na retificação, então seu índice não promove o bloqueio a FOR UPDATE.
        const string consulta = """
            SELECT restricao.conrelid::regclass::text || ' ' || restricao.conname
            FROM pg_constraint restricao JOIN pg_index indice ON indice.indexrelid = restricao.conindid
            WHERE restricao.confrelid = 'selecao.processos_seletivos'::regclass
              AND restricao.contype = 'f' AND NOT indice.indisprimary
            """;
        (await LerLinhasAsync(conexao, consulta)).Should().BeEmpty();
    }

    private async Task ListarReferenciasAsync(NpgsqlConnection conexao)
    {
        const string consulta = """
            SELECT conrelid::regclass::text || ' ' || conname || ' ' || pg_get_constraintdef(oid)
            FROM pg_constraint WHERE confrelid = 'selecao.processos_seletivos'::regclass AND contype = 'f'
            ORDER BY 1
            """;
        foreach (string referencia in await LerLinhasAsync(conexao, consulta))
        {
            saida.WriteLine(referencia);
        }
    }

    private static async Task<List<string>> LerLinhasAsync(NpgsqlConnection conexao, string consulta)
    {
        await using NpgsqlCommand comando = new(consulta, conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<string> linhas = [];
        while (await leitor.ReadAsync())
        {
            linhas.Add(leitor.GetString(0));
        }

        return linhas;
    }
}
