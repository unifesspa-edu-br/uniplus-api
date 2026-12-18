namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Extensions;

internal static class DiaCivilNoFuso
{
    internal static DateOnly Data(DateTimeOffset instante, TimeZoneInfo fuso) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, fuso).DateTime);

    internal static DateTimeOffset MeiaNoite(DateOnly data, TimeZoneInfo fuso) =>
        Instante(data, TimeOnly.MinValue, fuso);

    internal static DateTimeOffset Instante(DateOnly data, TimeOnly hora, TimeZoneInfo fuso)
    {
        DateTime local = data.ToDateTime(hora);
        if (fuso.IsInvalidTime(local))
        {
            local = PrimeiroHorarioValido(local, fuso);
        }

        TimeSpan deslocamento = fuso.IsAmbiguousTime(local)
            ? fuso.GetAmbiguousTimeOffsets(local).Max()
            : fuso.GetUtcOffset(local);
        return new DateTimeOffset(local, deslocamento).TruncadoEmMicrossegundos();
    }

    private static DateTime PrimeiroHorarioValido(DateTime local, TimeZoneInfo fuso)
    {
        DateTime fim = local;
        do
        {
            fim = fim.AddMinutes(1);
        }
        while (fuso.IsInvalidTime(fim));
        return EncontrarPrimeiroHorarioValido(local, fim, fuso);
    }

    private static DateTime EncontrarPrimeiroHorarioValido(DateTime local, DateTime fim, TimeZoneInfo fuso)
    {
        long inicio = local.Ticks;
        long final = fim.Ticks;
        while (final - inicio > 1)
        {
            long meio = inicio + ((final - inicio) / 2);
            if (fuso.IsInvalidTime(new DateTime(meio))) { inicio = meio; }
            else { final = meio; }
        }

        return new DateTime(final);
    }
}
