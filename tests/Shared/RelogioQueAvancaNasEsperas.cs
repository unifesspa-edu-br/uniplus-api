namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Microsoft.Extensions.Time.Testing;

/// <summary>
/// Para provar esperas longas sem esperar: cada espera pedida a este relógio adianta o relógio do teste pela duração dela e termina na hora.
/// </summary>
internal sealed class RelogioQueAvancaNasEsperas(FakeTimeProvider relogio) : TimeProvider
{
    /// <summary>As esperas pedidas, na ordem.</summary>
    internal List<TimeSpan> Esperas { get; } = [];

    public override DateTimeOffset GetUtcNow() => relogio.GetUtcNow();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        Esperas.Add(dueTime);
        relogio.Advance(dueTime);
        callback(state);
        return relogio.CreateTimer(static _ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }
}
