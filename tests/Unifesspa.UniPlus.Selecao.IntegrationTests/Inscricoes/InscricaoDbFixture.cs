namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Fixture xUnit com um banco só dela, copiado do modelo de <see cref="ServidorDeBancosDeTeste"/>, com o schema do
/// <see cref="UniPlusDbContext"/> subido por <c>PrepararOBancoAsync</c>, e expõe uma factory de
/// DbContext com os interceptors da produção, mais um provedor local real (AES-GCM + HMAC) para
/// provar o caminho de cifragem e índice cego (ADR-0121) da inscrição do candidato (issue #1858),
/// sem depender de Vault — mesmo desenho de <c>VinculoDiscenteDbFixture</c> (Discentes).
/// </summary>
public sealed class InscricaoDbFixture : IAsyncLifetime
{
    private string? _conexao;

    public string ConnectionString => _conexao ?? throw new InvalidOperationException("O banco de teste ainda não foi criado.");

    public IUniPlusEncryptionService Encryption { get; }

    public IUniPlusBlindIndexService BlindIndex { get; }

    public InscricaoDbFixture()
    {
        ServiceCollection services = new();
        services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
        services.AddUniPlusEncryption(configure: options =>
        {
            options.Provider = "local";
            options.LocalKey = Convert.ToBase64String(new byte[32]);
        });

        ServiceProvider provider = services.BuildServiceProvider();
        Encryption = provider.GetRequiredService<IUniPlusEncryptionService>();
        BlindIndex = provider.GetRequiredService<IUniPlusBlindIndexService>();
    }

    public async Task InitializeAsync() => _conexao = await ServidorDeBancosDeTeste.Comum.CriarBancoAsync().ConfigureAwait(false);

    public Task DisposeAsync() =>
        _conexao is null ? Task.CompletedTask : ServidorDeBancosDeTeste.Comum.ExcluirBancoAsync(_conexao);

    public UniPlusDbContext CreateDbContext()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>(
                UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(ConnectionString)
            .AddInterceptors(
                new SoftDeleteInterceptor(TimeProvider.System),
                new AuditableInterceptor(TimeProvider.System))
            .Options;

        return new MonolitoDbContext(options);
    }
}
