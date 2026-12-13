namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

public sealed class IdentidadeDasBancasRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData("UPDATE selecao.bancas SET chave_local = 'outra_chave' WHERE processo_seletivo_id = @processo AND lugar = 'FASE'", "23514")]
    [InlineData("UPDATE selecao.bancas SET lugar = 'ETAPA' WHERE processo_seletivo_id = @processo AND lugar = 'FASE'", "23503")]
    [InlineData("DELETE FROM selecao.bancas WHERE processo_seletivo_id = @processo AND lugar = 'FASE'", "23503")]
    [InlineData("DELETE FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @processo", "23514")]
    [InlineData("INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar) VALUES (gen_random_uuid(), @processo, 'sem_declaracao', 'FASE')", "23514")]
    [InlineData("UPDATE selecao.bancas_requeridas SET chave_local = 'divergente' WHERE processo_seletivo_id = @processo", "23514")]
    [InlineData("UPDATE selecao.bancas_requeridas SET id = gen_random_uuid() WHERE processo_seletivo_id = @processo", "23503")]
    [InlineData("UPDATE selecao.bancas_da_etapa SET id = (SELECT id FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @processo) WHERE processo_seletivo_id = @processo", "23503")]
    public async Task AlteracaoInconsistente_SomenteNoCommit_RecusaComSqlState(string sql, string estado)
    {
        Guid processo = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using ConexaoComTransacao abertura = await CenarioIdentidadeDasBancas.AbrirTransacaoAsync(fixture.ConnectionString);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, sql, processo);
        await abertura.ConfirmarRecusadoAsync(estado);
    }

    [Fact]
    public async Task ChaveRepetidaNoProcesso_IndiceUnicoRecusa()
    {
        Guid processo = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        Func<Task> alterar = () => CenarioIdentidadeDasBancas.ExecutarAsync(conexao, """
            UPDATE selecao.bancas SET chave_local =
              (SELECT chave_local FROM selecao.bancas WHERE processo_seletivo_id = @processo AND lugar = 'FASE')
            WHERE processo_seletivo_id = @processo AND lugar = 'ETAPA'
            """, processo);
        PostgresException erro = (await alterar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23505");
        erro.ConstraintName.Should().Be("ux_bancas_processo_chave_local");
    }

    [Fact]
    public async Task TrocarIdDaDeclaracao_IdentidadeAntigaSemDeclaracao_Recusada()
    {
        Guid processo = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using ConexaoComTransacao abertura = await CenarioIdentidadeDasBancas.AbrirTransacaoAsync(fixture.ConnectionString);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, """
            INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar)
            SELECT gen_random_uuid(), processo_seletivo_id, 'nova_chave', lugar FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @processo;
            UPDATE selecao.bancas_requeridas SET id = (SELECT id FROM selecao.bancas WHERE processo_seletivo_id = @processo AND chave_local = 'nova_chave'),
              chave_local = 'nova_chave' WHERE processo_seletivo_id = @processo;
            """, processo);
        await abertura.ConfirmarRecusadoAsync("23514");
    }

    [Fact]
    public async Task DeclaracaoEmOutroProcesso_RecusadaNaHoraPelaFase()
    {
        CenarioIdentidadeDasBancas cenario = new(fixture);
        Guid primeiro = await cenario.GravarAsync();
        Guid segundo = await cenario.GravarAsync();
        await using ConexaoComTransacao abertura = await CenarioIdentidadeDasBancas.AbrirTransacaoAsync(fixture.ConnectionString);
        await using NpgsqlCommand comando = new("UPDATE selecao.bancas_requeridas SET processo_seletivo_id = @segundo WHERE processo_seletivo_id = @primeiro", abertura.Conexao);
        comando.Parameters.AddWithValue("primeiro", primeiro);
        comando.Parameters.AddWithValue("segundo", segundo);
        Func<Task> mover = async () => await comando.ExecuteNonQueryAsync();
        (await mover.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23503");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RemoverIdentidadeEDeclaracao_MesmaTransacao_AceitaQualquerOrdem(bool identidadePrimeiro)
    {
        Guid processo = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using ConexaoComTransacao abertura = await CenarioIdentidadeDasBancas.AbrirTransacaoAsync(fixture.ConnectionString);
        string identidade = "DELETE FROM selecao.bancas WHERE processo_seletivo_id = @processo AND lugar = 'FASE'";
        string declaracao = "DELETE FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @processo";
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, identidadePrimeiro ? identidade : declaracao, processo);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, identidadePrimeiro ? declaracao : identidade, processo);
        await abertura.Transacao.CommitAsync();
    }
}
