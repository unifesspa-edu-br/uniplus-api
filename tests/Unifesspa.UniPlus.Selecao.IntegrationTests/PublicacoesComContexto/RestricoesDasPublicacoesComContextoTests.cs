namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

public sealed class RestricoesDasPublicacoesComContextoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Theory]
    [InlineData("processo_seletivo_id")]
    [InlineData("versao_configuracao_id")]
    [InlineData("item_do_edital")]
    [InlineData("chamada_id")]
    [InlineData("ciclo")]
    [InlineData("ato_id")]
    public async Task ColunaObrigatoriaDaExtensao_Nula_ERecusada(string coluna)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid ato = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(ato));
        string sql = cenario.InserirPublicacao(ato, colunaNula: coluna);
        if (coluna == "ato_id")
        {
            sql = sql.Replace($"'{ato}'", "NULL", StringComparison.Ordinal);
        }
        await ConferirNulidadeAsync(conexao, cenario, sql, coluna, "publicacoes_com_contexto");
    }

    [Theory]
    [InlineData("processo_seletivo_id")]
    [InlineData("chamada_id")]
    [InlineData("ato_definitivo_id")]
    [InlineData("ato_preliminar_id")]
    public async Task ColunaObrigatoriaDaComposicao_Nula_ERecusada(string coluna)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid preliminar = Guid.NewGuid();
        Guid definitivo = Guid.NewGuid();
        await PrepararComposicaoAsync(conexao, cenario, preliminar, definitivo);
        string sql = $"""
            INSERT INTO selecao.preliminares_do_definitivo (ato_definitivo_id, ato_preliminar_id, processo_seletivo_id, chamada_id)
            VALUES ({(coluna == "ato_definitivo_id" ? "NULL" : $"'{definitivo}'")}, {(coluna == "ato_preliminar_id" ? "NULL" : $"'{preliminar}'")},
                {(coluna == "processo_seletivo_id" ? "NULL" : $"'{cenario.Processo}'")}, {(coluna == "chamada_id" ? "NULL" : $"'{cenario.Chamada}'")})
            """;
        await ConferirNulidadeAsync(conexao, cenario, sql, coluna, "preliminares_do_definitivo");
        await ConferirComposicaoValidaAsync(conexao, cenario, preliminar, definitivo);
    }

    private static async Task ConferirComposicaoValidaAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, Guid preliminar, Guid definitivo)
    {
        string sql = $"INSERT INTO selecao.preliminares_do_definitivo (ato_definitivo_id, ato_preliminar_id, processo_seletivo_id, chamada_id) VALUES ('{definitivo}', '{preliminar}', '{cenario.Processo}', '{cenario.Chamada}')";
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
        (await cenario.ContarAsync(conexao, "preliminares_do_definitivo")).Should().Be(1);
    }

    private static Task PrepararComposicaoAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, Guid preliminar, Guid definitivo)
    {
        string publicacao = cenario.InserirPublicacao(definitivo).Replace("|PRELIMINAR", "|DEFINITIVO", StringComparison.Ordinal);
        return CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(preliminar) + cenario.InserirPublicacao(preliminar)
            + cenario.InserirAto(definitivo) + publicacao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AntecessoraNula_PrimeiroCicloAceitaESegundoRecusa(bool porBanca)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid primeiro = Guid.NewGuid();
        Guid segundo = Guid.NewGuid();
        Guid? banca = porBanca ? cenario.Banca : null;
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(primeiro) + cenario.InserirPublicacao(primeiro, banca));
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(segundo));
        PostgresException erro = await RecusaAsync(conexao, cenario.InserirPublicacao(segundo, banca, 2));
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_publicacoes_com_contexto_antecessora");
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(1);
    }

    [Theory]
    [InlineData("tipo_codigo", "'OUTRO'", "23503", "fk_publicacoes_com_contexto_ato")]
    [InlineData("item_do_edital", "'item'", "23514", "ck_atos_do_processo_ciclo_so_na_original")]
    public async Task AtoComExtensao_AlteracaoDaIdentidade_ERecusada(string coluna, string valor, string estado, string restricao)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid ato = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(ato) + cenario.InserirPublicacao(ato));
        PostgresException erro = await RecusaAsync(conexao, $"UPDATE selecao.atos_do_processo SET {coluna} = {valor} WHERE id = '{ato}'");
        erro.SqlState.Should().Be(estado);
        erro.ConstraintName.Should().Be(restricao);
        (await cenario.ContarAsync(conexao, "atos_do_processo")).Should().Be(1);
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(1);
    }

    [Fact]
    public async Task MesmaOcorrencia_ConsolidadoEBanca_SaoDistintos()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid primeiro = Guid.NewGuid();
        Guid segundo = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(primeiro) + cenario.InserirPublicacao(primeiro));
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(segundo) + cenario.InserirPublicacao(segundo, cenario.Banca));
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(2);
    }

    private static async Task ConferirNulidadeAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, string sql, string coluna, string tabela)
    {
        long antes = await cenario.ContarAsync(conexao, tabela);
        PostgresException erro = await RecusaAsync(conexao, sql);
        erro.SqlState.Should().Be("23502");
        erro.ColumnName.Should().Be(coluna);
        (await cenario.ContarAsync(conexao, tabela)).Should().Be(antes);
    }

    private static async Task<PostgresException> RecusaAsync(NpgsqlConnection conexao, string sql)
    {
        Func<Task> executar = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
        return (await executar.Should().ThrowAsync<PostgresException>()).Which;
    }
}
