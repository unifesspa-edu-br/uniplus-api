namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

public sealed class IdentidadeDasBancasScriptTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string PrepararEstadoAntigo = """
        ALTER TABLE selecao.bancas_requeridas DROP CONSTRAINT fk_bancas_requeridas_banca;
        ALTER TABLE selecao.bancas_da_etapa DROP CONSTRAINT fk_bancas_da_etapa_banca;
        DROP TRIGGER trg_bancas_uma_declaracao ON selecao.bancas;
        DROP TRIGGER trg_bancas_uma_declaracao ON selecao.bancas_requeridas;
        DROP TRIGGER trg_bancas_uma_declaracao ON selecao.bancas_da_etapa;
        DELETE FROM selecao.bancas;
        """;

    [Fact]
    public async Task Script_DadosAntigos_CopiaDeclaracoesEReexecucaoNaoAltera()
    {
        await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using ConexaoComTransacao abertura = await CenarioIdentidadeDasBancas.AbrirTransacaoAsync(fixture.ConnectionString);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, PrepararEstadoAntigo);
        string script = await RecursosDeMigracao.LerAsync(typeof(IdentidadeDaBancaConfiguration).Assembly, RecursosDeMigracao.IdentidadeDasBancas);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, script);
        long diferencasAposPrimeiraExecucao = await ConferenciaDeIdentidadesDasBancas.ContarAsync(abertura.Conexao);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, script);
        diferencasAposPrimeiraExecucao.Should().Be(0);
        (await ConferenciaDeIdentidadesDasBancas.ContarAsync(abertura.Conexao)).Should().Be(0);
        await abertura.Transacao.RollbackAsync();
    }

    [Theory]
    [InlineData("id", "23505")]
    [InlineData("chave", "23505")]
    [InlineData("divergencia", "23514")]
    public async Task Script_DadosAntigosInconsistentes_AbortaSemGravar(string caso, string estado)
    {
        Guid processo = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using ConexaoComTransacao abertura = await CenarioIdentidadeDasBancas.AbrirTransacaoAsync(fixture.ConnectionString);
        await CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, PrepararEstadoAntigo);
        await PrepararColisaoAsync(abertura.Conexao, processo, caso);
        long antes = await ContarAsync(abertura.Conexao);
        await abertura.Transacao.SaveAsync("antes_script");
        string script = await RecursosDeMigracao.LerAsync(typeof(IdentidadeDaBancaConfiguration).Assembly, RecursosDeMigracao.IdentidadeDasBancas);
        Func<Task> executar = () => CenarioIdentidadeDasBancas.ExecutarAsync(abertura.Conexao, script);
        (await executar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(estado);
        await abertura.Transacao.RollbackAsync("antes_script");
        (await ContarAsync(abertura.Conexao)).Should().Be(antes);
    }

    private static async Task PrepararColisaoAsync(NpgsqlConnection conexao, Guid processo, string caso)
    {
        string sql = caso switch
        {
            "id" => "UPDATE selecao.bancas_da_etapa SET id = (SELECT id FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @p) WHERE processo_seletivo_id = @p",
            "chave" => "UPDATE selecao.bancas_da_etapa SET chave_local = (SELECT chave_local FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @p) WHERE processo_seletivo_id = @p",
            _ => "INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar) SELECT id, processo_seletivo_id, 'divergente', lugar FROM selecao.bancas_requeridas WHERE processo_seletivo_id = @p"
        };
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("p", processo);
        await comando.ExecuteNonQueryAsync();
    }

    private static async Task<long> ContarAsync(NpgsqlConnection conexao)
    {
        await using NpgsqlCommand comando = new("SELECT count(*) FROM selecao.bancas", conexao);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

}
