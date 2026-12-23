namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
public sealed class CalculosDaClassificacaoSomenteInsercaoTests(CalculoGravadoDbFixture fixture) : IClassFixture<CalculoGravadoDbFixture>
{
    public static TheoryData<string, string> OperacoesProibidas()
    {
        TheoryData<string, string> operacoes = [];
        foreach (string tabela in CenarioDoCalculoDaClassificacao.Tabelas)
        {
            string coluna = tabela == "calculos_da_classificacao" ? "id" : "calculo_id";
            operacoes.Add(tabela, $"UPDATE selecao.{tabela} SET {coluna} = {coluna}");
            operacoes.Add(tabela, $"DELETE FROM selecao.{tabela}");
            operacoes.Add(tabela, $"TRUNCATE selecao.{tabela} CASCADE");
        }

        return operacoes;
    }

    [Theory(DisplayName = "O banco recusa alterar, apagar ou esvaziar cada tabela do registro, e as linhas continuam lá")]
    [MemberData(nameof(OperacoesProibidas))]
    public async Task Alterar_TabelaDoRegistro_RecusaEMantemAsLinhas(string tabela, string sql)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        long antes = await ContarAsync(conexao, tabela);
        antes.Should().BePositive();
        await using NpgsqlCommand comando = new(sql, conexao);

        PostgresException erro = (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;

        (erro.SqlState, erro.TableName).Should().Be((PostgresErrorCodes.CheckViolation, tabela));
        (await ContarAsync(conexao, tabela)).Should().Be(antes);
    }

    private static async Task<long> ContarAsync(NpgsqlConnection conexao, string tabela)
    {
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM selecao.{tabela}", conexao);
        return (long)(await comando.ExecuteScalarAsync() ?? throw new InvalidOperationException("Contagem ausente."));
    }
}
