namespace Unifesspa.UniPlus.Selecao.IntegrationTests.RolDeRegras;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Fixture xUnit com um banco só dela, copiado do modelo de <see cref="ServidorDeBancosDeTeste"/>, com o
/// schema do <see cref="UniPlusDbContext"/> subido por <c>PrepararOBancoAsync</c> —
/// inclui as migrations do <c>regras_do_catalogo</c> (da <c>AddRolDeRegras</c>,
/// Story #772, em diante) e o seed das regras <c>v1</c> do
/// <c>RegraCatalogoSeed</c>, validando ponta-a-ponta contra Postgres real.
/// </summary>
public sealed class RegraCatalogoDbFixture : IAsyncLifetime
{
    private string? _conexao;

    private string ConnectionString => _conexao ?? throw new InvalidOperationException("O banco de teste ainda não foi criado.");

    public async Task InitializeAsync() => _conexao = await ServidorDeBancosDeTeste.Comum.CriarBancoAsync().ConfigureAwait(false);

    public Task DisposeAsync() =>
        _conexao is null ? Task.CompletedTask : ServidorDeBancosDeTeste.Comum.ExcluirBancoAsync(_conexao);

    public UniPlusDbContext CreateDbContext()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(ConnectionString, ServidorDeBancosDeTeste.UsarOHistoricoDoModelo)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null))
            .Options;

        return new MonolitoDbContext(options);
    }
}
