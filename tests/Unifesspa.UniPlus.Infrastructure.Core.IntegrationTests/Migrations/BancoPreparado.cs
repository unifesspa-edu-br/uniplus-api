namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Migrations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>Um servidor PostgreSQL com um banco já preparado, copiado para cada teste.</summary>
public abstract class BancoPreparado(string imagem) : IAsyncLifetime
{
    private const string Modelo = "modelo";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(imagem)
        .WithUsername("uniplus_test")
        .WithPassword("uniplus_test")
        .Build();

    private int _bancos;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await ExecutarNoServidorAsync($"CREATE DATABASE {Modelo}");
        using AvisosRegistrados avisos = new();
        await SubirAsync(CadeiaDe(Modelo), avisos);
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    public Task<string> CopiarAsync() => CriarAsync($" TEMPLATE {Modelo}");

    public Task<string> CriarVazioAsync() => CriarAsync(string.Empty);

    internal static async Task SubirAsync(string cadeia, AvisosRegistrados avisos)
    {
        using ILoggerFactory registros = LoggerFactory.Create(construtor => construtor.AddProvider(avisos));
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(cadeia, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", UniPlusDbContext.EsquemaDaPlataforma))
            .UseSnakeCaseNamingConvention()
            .UseLoggerFactory(registros)
            .Options;
        await using MonolitoDbContext contexto = new(opcoes);
        await contexto.PrepararOBancoAsync();
    }

    private async Task<string> CriarAsync(string origem)
    {
        string nome = $"copia_{Interlocked.Increment(ref _bancos)}";
        await ExecutarNoServidorAsync($"CREATE DATABASE {nome}{origem}");
        return CadeiaDe(nome);
    }

    // Sem reaproveitar conexões: a cópia exige que ninguém esteja ligado ao banco de origem.
    private string CadeiaDe(string banco) =>
        new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = banco, Pooling = false }.ConnectionString;

    private async Task ExecutarNoServidorAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(CadeiaDe("postgres"));
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }
}

public sealed class BancoPreparadoNoPostgres16() : BancoPreparado("postgres:16-alpine");

public sealed class BancoPreparadoNoPostgres18() : BancoPreparado("postgres:18-alpine");
