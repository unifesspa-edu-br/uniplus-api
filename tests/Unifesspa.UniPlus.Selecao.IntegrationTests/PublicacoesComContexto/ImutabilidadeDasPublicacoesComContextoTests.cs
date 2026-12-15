namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

public sealed class ImutabilidadeDasPublicacoesComContextoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Fact]
    public Task Extensao_Update_ERecusado() => ConferirAsync("publicacoes_com_contexto", true);

    [Fact]
    public Task Extensao_Delete_ERecusado() => ConferirAsync("publicacoes_com_contexto", false);

    [Fact]
    public Task Composicao_Update_ERecusado() => ConferirAsync("preliminares_do_definitivo", true);

    [Fact]
    public Task Composicao_Delete_ERecusado() => ConferirAsync("preliminares_do_definitivo", false);

    private async Task ConferirAsync(string tabela, bool atualizar)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        await PrepararComposicaoAsync(conexao, cenario);
        string comando = atualizar ? $"UPDATE selecao.{tabela} SET chamada_id = chamada_id" : $"DELETE FROM selecao.{tabela}";
        comando += $" WHERE processo_seletivo_id = '{cenario.Processo}'";
        Func<Task> executar = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, comando);
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("55006");
        erro.TableName.Should().Be(tabela);
        erro.MessageText.Should().Be("O registro da publicação com contexto permite somente inclusão.");
        (await cenario.ContarAsync(conexao, "atos_do_processo")).Should().Be(2);
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(2);
        (await cenario.ContarAsync(conexao, "preliminares_do_definitivo")).Should().Be(1);
    }

    private static async Task PrepararComposicaoAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario)
    {
        Guid preliminar = Guid.NewGuid();
        Guid definitivo = Guid.NewGuid();
        string segunda = cenario.InserirPublicacao(definitivo).Replace("|PRELIMINAR", "|DEFINITIVO", StringComparison.Ordinal);
        string composicao = $"INSERT INTO selecao.preliminares_do_definitivo (ato_definitivo_id, ato_preliminar_id, processo_seletivo_id, chamada_id) VALUES ('{definitivo}', '{preliminar}', '{cenario.Processo}', '{cenario.Chamada}')";
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(preliminar) + cenario.InserirPublicacao(preliminar) + cenario.InserirAto(definitivo) + segunda + composicao);
    }
}
