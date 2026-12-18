namespace Unifesspa.UniPlus.Kernel.Tempo;

/// <summary>O dia civil de um instante em um fuso.</summary>
public static class DiaCivilNoFusoExtensions
{
    /// <summary>O dia civil de <paramref name="instante"/> em <paramref name="fuso"/>.</summary>
    public static DateOnly DiaCivilDe(this TimeZoneInfo fuso, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(fuso);

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, fuso).DateTime);
    }
}
