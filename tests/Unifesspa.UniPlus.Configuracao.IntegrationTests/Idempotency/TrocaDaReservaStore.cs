namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Idempotency;

using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

internal sealed class TrocaDaReservaStore(EfCoreIdempotencyStore store) : IIdempotencyStore
{
    public Guid Antiga { get; private set; }
    public Guid Nova { get; private set; }
    public TimeSpan Prazo { get; private set; }

    public Task<IdempotencyLookupResult> LookupAsync(string scope, string endpoint, string idempotencyKey, string bodyHash, CancellationToken cancellationToken) =>
        store.LookupAsync(scope, endpoint, idempotencyKey, bodyHash, cancellationToken);

    public async Task<Guid?> TryReserveAsync(string scope, string endpoint, string idempotencyKey, string bodyHash,
        DateTimeOffset createdAt, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        Prazo = expiresAt - createdAt;
        Antiga = (await store.TryReserveAsync(scope, endpoint, idempotencyKey, bodyHash, createdAt, expiresAt, cancellationToken))!.Value;
        await store.DeleteAsync(Antiga, cancellationToken);
        Nova = (await store.TryReserveAsync(scope, endpoint, idempotencyKey, bodyHash, createdAt, expiresAt, cancellationToken))!.Value;
        return Antiga;
    }

    public Task<bool> PrenderAsync(Guid reservaId, CancellationToken cancellationToken) => store.PrenderAsync(reservaId, cancellationToken);

    public Task<int> CompleteAsync(Guid reservaId, int responseStatus, string? responseHeadersJson, byte[] responseBodyCipher,
        DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        store.CompleteAsync(reservaId, responseStatus, responseHeadersJson, responseBodyCipher, expiresAt, cancellationToken);

    public Task DeleteAsync(Guid reservaId, CancellationToken cancellationToken) => store.DeleteAsync(reservaId, cancellationToken);
}
