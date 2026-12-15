namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

public sealed class ProtecaoDasPublicacoesComContextoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Theory]
    [InlineData("TRUNCATE TABLE selecao.publicacoes_com_contexto, selecao.preliminares_do_definitivo", "publicacoes_com_contexto")]
    [InlineData("TRUNCATE TABLE selecao.preliminares_do_definitivo", "preliminares_do_definitivo")]
    public async Task Truncate_NasTabelasDaPublicacaoComContexto_ERecusado(string comando, string tabela)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        Func<Task> operacao = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, comando);
        PostgresException erro = (await operacao.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("55006");
        erro.TableName.Should().Be(tabela);
        erro.MessageText.Should().Be("O registro da publicação com contexto permite somente inclusão.");
    }
}
