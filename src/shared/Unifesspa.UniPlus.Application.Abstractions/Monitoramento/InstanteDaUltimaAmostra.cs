namespace Unifesspa.UniPlus.Application.Abstractions.Monitoramento;

/// <summary>
/// O instante da última amostra de uma métrica; o valor é guardado com
/// <see cref="Interlocked"/> porque a amostragem e a coleta são threads diferentes.
/// </summary>
public sealed class InstanteDaUltimaAmostra
{
    private readonly TimeProvider _relogio;
    private long _emTicks;

    public InstanteDaUltimaAmostra(TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);

        _relogio = relogio;
        _emTicks = relogio.GetUtcNow().UtcTicks;
    }

    /// <summary>Marca a amostra do instante atual do relógio.</summary>
    public void Registrar() => Registrar(_relogio.GetUtcNow());

    /// <summary>Marca a amostra com um instante já lido, para os outros valores da mesma amostra usarem o mesmo.</summary>
    public void Registrar(DateTimeOffset instante) => Interlocked.Exchange(ref _emTicks, instante.UtcTicks);

    /// <summary>Segundos desde o último registro; zero se o relógio voltou no tempo.</summary>
    public double IdadeEmSegundos() =>
        Math.Max(0, (_relogio.GetUtcNow() - new DateTimeOffset(Interlocked.Read(ref _emTicks), TimeSpan.Zero)).TotalSeconds);
}
