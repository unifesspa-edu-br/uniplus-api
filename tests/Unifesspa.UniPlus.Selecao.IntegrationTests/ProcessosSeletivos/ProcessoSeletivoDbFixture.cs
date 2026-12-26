namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Fixture xUnit com um banco só dela, copiado do modelo de <see cref="ServidorDeBancosDeTeste"/>, com o
/// schema do <see cref="UniPlusDbContext"/> subido por <c>PrepararOBancoAsync</c>
/// (Story #758) — valida ponta-a-ponta que a migration squash aplica sem
/// erro contra Postgres real e que o agregado <c>ProcessoSeletivo</c>
/// (raiz + 5 dimensões de configuração) persiste e recarrega corretamente
/// via EF Core.
/// </summary>
public sealed class ProcessoSeletivoDbFixture : IAsyncLifetime
{
    private string? _conexao;

    /// <summary>
    /// Conexão do banco — pública para os testes que provam garantias do
    /// BANCO (triggers, constraints, catálogo) e por isso precisam falar SQL
    /// cru via <c>NpgsqlConnection</c>, sem passar pelo EF Core: o que se está
    /// provando é justamente que o banco recusa o que o agregado nunca faria.
    /// </summary>
    public string ConnectionString => _conexao ?? throw new InvalidOperationException("O banco de teste ainda não foi criado.");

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
