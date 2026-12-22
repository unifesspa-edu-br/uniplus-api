namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class GuardaFaseEPeriodoDaChamadaTests : IAsyncLifetime, IDisposable
{
    private const string ChamadaAntiga = """
        INSERT INTO ingresso.chamadas (id, edital_id, numero, status, data_publicacao, prazo_manifestacao, created_at, is_deleted)
        VALUES ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 1, 'AGENDADA',
                '2026-01-15 09:30:00+00', '2026-01-20 09:30:00+00', '2026-01-15 09:30:00+00', false);
        """;

    private const string ChamadaNova = """
        INSERT INTO ingresso.chamadas (id, processo_seletivo_id, fase_chave, versao_configuracao_id, numero, status,
            data_publicacao, inicio_do_envio, fim_do_envio, created_at, is_deleted)
        VALUES ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'habilitacao',
                '20000000-0000-0000-0000-000000000001', 1, 'AGENDADA', '2026-01-15 09:30:00+00',
                '2026-01-16 09:30:00+00', '2026-01-20 09:30:00+00', '2026-01-15 09:30:00+00', false);
        """;

    private readonly BancoParadoNaMigrationAnterior _banco = new("GuardaFaseEPeriodoDaChamada");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migration_SemRegistro_TrocaAsColunasEVolta()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await ColunasDaChamadaAsync()).Should().Contain("processo_seletivo_id").And.NotContain("edital_id");

        await _banco.Migrador.MigrateAsync(_banco.Anterior);

        (await ColunasDaChamadaAsync()).Should().Contain("edital_id").And.NotContain("processo_seletivo_id");
    }

    [Fact]
    public async Task Migration_ComChamadaGravada_RecusaEConservaORegistro()
    {
        await _banco.ExecutarSqlAsync(ChamadaAntiga);

        Func<Task> migrar = () => _banco.Migrador.MigrateAsync(_banco.Atual);

        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText
            .Should().StartWith("Há chamada ou convocação gravada");
        (await _banco.ContarAsync("SELECT count(*) FROM ingresso.chamadas WHERE edital_id = '10000000-0000-0000-0000-000000000001'"))
            .Should().Be(1);
    }

    [Fact]
    public async Task Migration_VoltaComChamadaGravada_RecusaEConservaORegistro()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await _banco.ExecutarSqlAsync(ChamadaNova);

        Func<Task> voltar = () => _banco.Migrador.MigrateAsync(_banco.Anterior);

        (await voltar.Should().ThrowAsync<PostgresException>()).Which.MessageText
            .Should().StartWith("Há chamada ou convocação gravada");
        (await _banco.ContarAsync("SELECT count(*) FROM ingresso.chamadas WHERE fase_chave = 'habilitacao'")).Should().Be(1);
    }

    private Task<string[]> ColunasDaChamadaAsync() => _banco.LerStringsAsync(
        "SELECT column_name::text FROM information_schema.columns WHERE table_schema = 'ingresso' AND table_name = 'chamadas'");
}
