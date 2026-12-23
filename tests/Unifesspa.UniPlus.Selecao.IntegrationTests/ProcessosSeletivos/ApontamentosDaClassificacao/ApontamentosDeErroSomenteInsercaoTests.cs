namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
public sealed class ApontamentosDeErroSomenteInsercaoTests(ApontamentoGravadoDbFixture fixture) : IClassFixture<ApontamentoGravadoDbFixture>
{
    [Theory(DisplayName = "O banco recusa alterar, apagar ou esvaziar a tabela dos apontamentos, e as linhas continuam lá")]
    [InlineData("UPDATE selecao.erros_apontados_no_calculo SET apontado_por_nome = NULL")]
    [InlineData("DELETE FROM selecao.erros_apontados_no_calculo")]
    [InlineData("TRUNCATE selecao.erros_apontados_no_calculo")]
    public async Task Alterar_TabelaDosApontamentos_RecusaEMantemAsLinhas(string sql)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(sql, conexao);

        PostgresException erro = (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;

        (erro.SqlState, erro.TableName).Should().Be((PostgresErrorCodes.CheckViolation, "erros_apontados_no_calculo"));
        await using NpgsqlCommand contagem = new("SELECT count(*) FROM selecao.erros_apontados_no_calculo", conexao);
        (await contagem.ExecuteScalarAsync()).Should().Be(2L);
    }
}
