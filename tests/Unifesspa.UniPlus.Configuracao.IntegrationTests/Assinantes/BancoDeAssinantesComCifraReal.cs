namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Postgres efêmero com o schema completo e a cifra local real (AES-GCM e índice cego HMAC, ADR-0121), para provar o
/// cadastro de assinantes gravado e lido pelo repositório de produção, sem Vault.
/// </summary>
public sealed class BancoDeAssinantesComCifraReal : IAsyncLifetime
{
    private PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("uniplus_assinantes_tests")
        .WithUsername("uniplus_test")
        .WithPassword("uniplus_test")
        .Build();

    public BancoDeAssinantesComCifraReal()
    {
        ServiceCollection services = new();
        services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
        services.AddUniPlusEncryption(configure: options =>
        {
            options.Provider = "local";
            options.LocalKey = Convert.ToBase64String(new byte[32]);
        });

        ServiceProvider provider = services.BuildServiceProvider();
        Cifra = provider.GetRequiredService<IUniPlusEncryptionService>();
        IndiceCego = provider.GetRequiredService<IUniPlusBlindIndexService>();
    }

    public string ConnectionString => Postgres.GetConnectionString();

    internal IUniPlusEncryptionService Cifra { get; }

    internal IUniPlusBlindIndexService IndiceCego { get; }

    public async Task InitializeAsync()
    {
        await Postgres.StartAsync().ConfigureAwait(false);
        await using UniPlusDbContext contexto = CriarContexto();
        await contexto.PrepararOBancoAsync().ConfigureAwait(false);
    }

    public async Task DisposeAsync() => await Postgres.DisposeAsync().ConfigureAwait(false);

    internal UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options =
            new DbContextOptionsBuilder<MonolitoDbContext>()
                .UseNpgsql(ConnectionString)
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(
                    new SoftDeleteInterceptor(TimeProvider.System, null),
                    new AuditableInterceptor(TimeProvider.System, null))
                .Options;

        return new MonolitoDbContext(options);
    }
}
