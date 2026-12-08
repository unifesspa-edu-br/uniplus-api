namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

/// <summary>Persiste as reservas e respostas de idempotência.</summary>
public interface IIdempotencyStore
{
    Task<IdempotencyLookupResult> LookupAsync(
        string scope, string endpoint, string idempotencyKey, string bodyHash, CancellationToken cancellationToken);

    Task<Guid?> TryReserveAsync(
        string scope, string endpoint, string idempotencyKey, string bodyHash,
        DateTimeOffset createdAt, DateTimeOffset expiresAt, CancellationToken cancellationToken);

    Task<bool> PrenderAsync(Guid reservaId, CancellationToken cancellationToken);

    Task<int> CompleteAsync(
        Guid reservaId, int responseStatus, string? responseHeadersJson, byte[] responseBodyCipher,
        DateTimeOffset expiresAt, CancellationToken cancellationToken);

    Task DeleteAsync(Guid reservaId, CancellationToken cancellationToken);
}
