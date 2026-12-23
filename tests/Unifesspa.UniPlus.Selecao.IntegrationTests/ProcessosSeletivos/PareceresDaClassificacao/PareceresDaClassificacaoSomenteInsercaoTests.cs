namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
public sealed class PareceresDaClassificacaoSomenteInsercaoTests(ParecerGravadoDbFixture fixture) : IClassFixture<ParecerGravadoDbFixture>
{
    [Theory(DisplayName = "O banco recusa alterar, apagar ou esvaziar as tabelas dos pareceres, e as linhas continuam lá")]
    [InlineData("pareceres_da_classificacao", "UPDATE selecao.pareceres_da_classificacao SET decidido_por_nome = NULL")]
    [InlineData("pareceres_da_classificacao", "DELETE FROM selecao.pareceres_da_classificacao")]
    [InlineData("pareceres_da_classificacao", "TRUNCATE selecao.pareceres_da_classificacao CASCADE")]
    [InlineData("itens_descumpridos_do_parecer", "UPDATE selecao.itens_descumpridos_do_parecer SET item = '1'")]
    [InlineData("itens_descumpridos_do_parecer", "DELETE FROM selecao.itens_descumpridos_do_parecer")]
    [InlineData("itens_descumpridos_do_parecer", "TRUNCATE selecao.itens_descumpridos_do_parecer")]
    public async Task Alterar_TabelaDosPareceres_RecusaEMantemAsLinhas(string tabela, string sql)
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
        return (long)(await comando.ExecuteScalarAsync())!;
    }
}
