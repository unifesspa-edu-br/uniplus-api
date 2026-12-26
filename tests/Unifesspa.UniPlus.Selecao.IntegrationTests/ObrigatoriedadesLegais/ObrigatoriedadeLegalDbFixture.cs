namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ObrigatoriedadesLegais;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Fixture xUnit com um banco só dela, copiado do modelo de <see cref="ServidorDeBancosDeTeste"/>, com o
/// schema do <see cref="UniPlusDbContext"/> subido por <c>PrepararOBancoAsync</c>,
/// e expõe uma factory de <see cref="UniPlusDbContext"/> com os MESMOS
/// interceptors da produção (Soft Delete + Auditable + Histórico de
/// <c>ObrigatoriedadeLegal</c>).
/// </summary>
/// <remarks>
/// <para>
/// Story #460 exige validação ponta-a-ponta de:
/// <list type="bullet">
///   <item>Persistência de <c>ObrigatoriedadeLegal</c> + materialização do
///   payload jsonb canônico do predicado.</item>
///   <item>Inserção atômica em <c>historicos_da_obrigatoriedade</c> via
///   <see cref="ObrigatoriedadeLegalHistoricoInterceptor"/>.</item>
///   <item>UNIQUE parcial sobre <c>hash</c> (apenas para linhas vigentes).</item>
///   <item>btree_gist + EXCLUDE constraint sobre janelas temporais da
///   junction <c>obrigatoriedade_legal_areas_de_interesse</c>.</item>
/// </list>
/// </para>
/// <para>
/// Esta fixture é deliberadamente independente da <c>CascadingFixture</c>
/// (que re-registra o DbContext apenas com Soft Delete + Auditable para
/// outbox messaging). Aqui o foco é o ciclo de vida do save de regras,
/// sem subir o Wolverine/Kafka/HTTP pipeline.
/// </para>
/// </remarks>
public sealed class ObrigatoriedadeLegalDbFixture : IAsyncLifetime
{
    private string? _conexao;

    public string ConnectionString => _conexao ?? throw new InvalidOperationException("O banco de teste ainda não foi criado.");

    public async Task InitializeAsync() => _conexao = await ServidorDeBancosDeTeste.Comum.CriarBancoAsync().ConfigureAwait(false);

    public Task DisposeAsync() =>
        _conexao is null ? Task.CompletedTask : ServidorDeBancosDeTeste.Comum.ExcluirBancoAsync(_conexao);

    /// <summary>
    /// Constrói um <see cref="UniPlusDbContext"/> com os 3 interceptors da
    /// produção. Quando <paramref name="userId"/> é informado, simula um
    /// <c>IUserContext</c> autenticado para o teste — caso contrário, os
    /// interceptors caem para o fallback <c>"system"</c>.
    /// </summary>
    public UniPlusDbContext CreateDbContext(string? userId)
    {
        StubUserContext? userContext = userId is null ? null : new StubUserContext(userId);

        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(ConnectionString, ServidorDeBancosDeTeste.UsarOHistoricoDoModelo)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                new SoftDeleteInterceptor(TimeProvider.System, userContext),
                new AuditableInterceptor(TimeProvider.System, userContext),
                new ObrigatoriedadeLegalHistoricoInterceptor(TimeProvider.System, userContext))
            .Options;

        return new MonolitoDbContext(options);
    }
}
