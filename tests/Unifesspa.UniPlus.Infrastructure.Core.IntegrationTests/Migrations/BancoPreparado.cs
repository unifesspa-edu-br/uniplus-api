namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Migrations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>Um servidor PostgreSQL com um banco já preparado, copiado para cada teste.</summary>
public abstract class BancoPreparado(string imagem) : IAsyncLifetime, IAsyncDisposable
{
    private readonly ServidorDeBancosDeTeste _servidor = new(PrepararAsync, imagem);

    public Task InitializeAsync() => Task.CompletedTask;

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    public async ValueTask DisposeAsync()
    {
        await _servidor.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    public async Task<string> CopiarAsync() => SemReaproveitarConexoes(await _servidor.CriarBancoAsync());

    public async Task<string> CriarVazioAsync() => SemReaproveitarConexoes(await _servidor.CriarVazioAsync());

    internal static async Task SubirAsync(string cadeia, AvisosRegistrados avisos)
    {
        using ILoggerFactory registros = LoggerFactory.Create(construtor => construtor.AddProvider(avisos));
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(cadeia, ServidorDeBancosDeTeste.UsarOHistoricoDoModelo)
            .UseSnakeCaseNamingConvention()
            .UseLoggerFactory(registros)
            .Options;
        await using MonolitoDbContext contexto = new(opcoes);
        await contexto.PrepararOBancoAsync();
    }

    private static async Task PrepararAsync(string cadeia)
    {
        using AvisosRegistrados avisos = new();
        await SubirAsync(cadeia, avisos);
    }

    private static string SemReaproveitarConexoes(string cadeia) =>
        new NpgsqlConnectionStringBuilder(cadeia) { Pooling = false }.ConnectionString;
}

public sealed class BancoPreparadoNoPostgres16() : BancoPreparado("postgres:16-alpine");

public sealed class BancoPreparadoNoPostgres18() : BancoPreparado("postgres:18-alpine");
