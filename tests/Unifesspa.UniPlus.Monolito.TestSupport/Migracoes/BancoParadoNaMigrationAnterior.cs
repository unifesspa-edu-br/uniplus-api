namespace Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class BancoParadoNaMigrationAnterior(string nomeDaMigration, string? esquemaDoHistorico = null) : IDisposable
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public MonolitoDbContext Contexto { get; private set; } = null!;
    public string Atual { get; private set; } = null!;
    public string Anterior { get; private set; } = null!;
    public string ConnectionString => _postgres.GetConnectionString();
    public IMigrator Migrador => Contexto.GetService<IMigrator>();

    public async Task InitializeAsync(bool migrar = true)
    {
        await _postgres.StartAsync();
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(ConnectionString, opcoes =>
            {
                if (esquemaDoHistorico is not null) opcoes.MigrationsHistoryTable("__EFMigrationsHistory", esquemaDoHistorico);
            }).UseSnakeCaseNamingConvention().Options;
        Contexto = new MonolitoDbContext(opcoes);
        if (migrar) await MigrarParaAnteriorAsync();
    }

    public async Task MigrarParaAnteriorAsync()
    {
        await PreRequisitosDoBanco.AplicarAsync(Contexto);
        string[] migracoes = [.. Contexto.Database.GetMigrations()];
        Atual = migracoes.Single(m => m.EndsWith("_" + nomeDaMigration, StringComparison.Ordinal));
        Anterior = migracoes[Array.IndexOf(migracoes, Atual) - 1];
        await Migrador.MigrateAsync(Anterior);
    }

    public async Task DisposeAsync()
    {
        await Contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => Contexto?.Dispose();

    public async Task AplicarNovamenteAsync(Migration migration)
    {
        ArgumentNullException.ThrowIfNull(migration);
        IMigrationsSqlGenerator gerador = Contexto.GetService<IMigrationsSqlGenerator>();
        foreach (MigrationCommand comando in gerador.Generate(migration.UpOperations))
        {
            await ExecutarSqlAsync(comando.CommandText);
        }
    }

    public async Task<int> ExecutarSqlAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        return await comando.ExecuteNonQueryAsync();
    }

    public async Task<long> ContarAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    public async Task ExecutarRecursoAsync(System.Reflection.Assembly assembly, string nome)
    {
        await using NpgsqlConnection conexao = new(ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new(await RecursosDeMigracao.LerAsync(assembly, nome), conexao, transacao);
        await comando.ExecuteNonQueryAsync();
        await transacao.CommitAsync();
    }

    public async Task<string[]> LerStringsAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<string> valores = [];
        while (await leitor.ReadAsync()) { valores.Add(leitor.GetString(0)); }
        return [.. valores];
    }
}
