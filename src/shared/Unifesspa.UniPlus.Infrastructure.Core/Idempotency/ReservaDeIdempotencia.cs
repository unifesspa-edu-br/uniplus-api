namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

internal sealed record ReservaDeIdempotencia(Guid Id, DateTimeOffset ExpiraEm);
