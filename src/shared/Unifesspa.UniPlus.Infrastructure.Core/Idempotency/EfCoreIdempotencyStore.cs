namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;

/// <summary>
/// Implementação <see cref="IIdempotencyStore"/> sobre o <see cref="UniPlusDbContext"/> único dos módulos. A entidade
/// <see cref="IdempotencyEntry"/> é mapeada no esquema da plataforma, e a chave única (Scope, Endpoint, IdempotencyKey)
/// impede colisão entre módulos.
/// </summary>
public sealed class EfCoreIdempotencyStore : IIdempotencyStore
{
    private const string PostgresUniqueViolationSqlState = "23505";

    private readonly UniPlusDbContext _db;
    private readonly TimeProvider _timeProvider;

    public EfCoreIdempotencyStore(UniPlusDbContext db, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<IdempotencyLookupResult> LookupAsync(
        string scope, string endpoint, string idempotencyKey, string bodyHash,
        CancellationToken cancellationToken)
    {
        IdempotencyEntry? entry = await LerAsync(scope, endpoint, idempotencyKey, cancellationToken).ConfigureAwait(false);

        if (entry is null || await DescartarSeExpiradaAsync(entry, bodyHash, cancellationToken).ConfigureAwait(false))
            return new IdempotencyLookupResult(IdempotencyOutcome.Miss, null);

        if (entry.ExpiresAt <= _timeProvider.GetUtcNow())
            entry = await LerAsync(scope, endpoint, idempotencyKey, cancellationToken).ConfigureAwait(false);

        return entry is null ? new IdempotencyLookupResult(IdempotencyOutcome.Miss, null) : Classificar(entry, bodyHash);
    }

    private Task<IdempotencyEntry?> LerAsync(string scope, string endpoint, string idempotencyKey, CancellationToken cancellationToken) =>
        _db.Set<IdempotencyEntry>().AsNoTracking()
            .FirstOrDefaultAsync(e => e.Scope == scope && e.Endpoint == endpoint && e.IdempotencyKey == idempotencyKey, cancellationToken);

    /// <summary>
    /// Reserva a chave numa transação curta própria. Só a violação UNIQUE (corrida com outra request) sinaliza
    /// reserva concorrente; outros <see cref="DbUpdateException"/> (FK, disco cheio, lock timeout) propagam para a
    /// infra de logs e o cliente recebe 5xx, em vez de serem mascarados como 409 ProcessingConflict.
    /// </summary>
    public async Task<Guid?> TryReserveAsync(
        string scope, string endpoint, string idempotencyKey, string bodyHash,
        DateTimeOffset createdAt, DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        IdempotencyEntry entry = NovaReserva(scope, endpoint, idempotencyKey, bodyHash, createdAt, expiresAt);
        _db.Set<IdempotencyEntry>().Add(entry);

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return entry.Id;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            _db.Set<IdempotencyEntry>().Entry(entry).State = EntityState.Detached;
            return null;
        }
    }

    public async Task<bool> PrenderAsync(Guid reservaId, CancellationToken cancellationToken)
    {
        List<IdempotencyEntry> entradas = await _db.Set<IdempotencyEntry>()
            .FromSqlInterpolated($"SELECT * FROM plataforma.chaves_de_idempotencia WHERE id = {reservaId} AND status = {IdempotencyStatus.Processing.Codigo()} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return entradas.Count == 1;
    }

    public Task<int> CompleteAsync(
        Guid reservaId, int responseStatus, string? responseHeadersJson, byte[] responseBodyCipher,
        DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        _db.Set<IdempotencyEntry>()
            .Where(e => e.Id == reservaId && e.Status == IdempotencyStatus.Processing)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, IdempotencyStatus.Completed)
                .SetProperty(e => e.ResponseStatus, (int?)responseStatus)
                .SetProperty(e => e.ResponseHeadersJson, responseHeadersJson)
                .SetProperty(e => e.EncryptedResponseBody, responseBodyCipher)
                .SetProperty(e => e.ExpiresAt, expiresAt.TruncadoEmMicrossegundos()), cancellationToken);

    public async Task DeleteAsync(Guid reservaId, CancellationToken cancellationToken)
    {
        await _db.Set<IdempotencyEntry>()
            .Where(e => e.Id == reservaId && e.Status == IdempotencyStatus.Processing)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Uma entrada vencida é descartada se a linha não estiver presa e, em processamento, o corpo corresponder.
    /// </summary>
    private async Task<bool> DescartarSeExpiradaAsync(IdempotencyEntry entry, string bodyHash, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (entry.ExpiresAt > now || (entry.Status == IdempotencyStatus.Processing
            && Classificar(entry, bodyHash).Outcome == IdempotencyOutcome.HitMismatch))
            return false;

        int removidas = await _db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM plataforma.chaves_de_idempotencia
            WHERE id = (SELECT id FROM plataforma.chaves_de_idempotencia
                        WHERE id = {entry.Id} AND expira_em <= {now} FOR UPDATE SKIP LOCKED)
            """, cancellationToken).ConfigureAwait(false);
        return removidas == 1;
    }

    private static IdempotencyLookupResult Classificar(IdempotencyEntry entry, string bodyHash)
    {
        if (!string.Equals(entry.BodyHash, bodyHash, StringComparison.Ordinal))
            return new IdempotencyLookupResult(IdempotencyOutcome.HitMismatch, entry);

        if (entry.Status == IdempotencyStatus.Processing)
            return new IdempotencyLookupResult(IdempotencyOutcome.Processing, entry);

        return new IdempotencyLookupResult(IdempotencyOutcome.HitMatch, entry);
    }

    private static IdempotencyEntry NovaReserva(
        string scope, string endpoint, string idempotencyKey, string bodyHash, DateTimeOffset createdAt, DateTimeOffset expiresAt) =>
        new()
        {
            Scope = scope,
            Endpoint = endpoint,
            IdempotencyKey = idempotencyKey,
            BodyHash = bodyHash,
            Status = IdempotencyStatus.Processing,
            ExpiresAt = expiresAt.TruncadoEmMicrossegundos(),
            CreatedAt = createdAt.TruncadoEmMicrossegundos(),
        };

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg && pg.SqlState == PostgresUniqueViolationSqlState;
}
