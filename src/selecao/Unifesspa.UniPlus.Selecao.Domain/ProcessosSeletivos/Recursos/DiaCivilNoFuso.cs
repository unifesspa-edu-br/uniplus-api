namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class DiaCivilNoFuso
{
    internal static (DateOnly Data, TimeOnly Hora) DataEHora(DateTimeOffset instante, TimeZoneInfo fuso)
    {
        DateTime local = TimeZoneInfo.ConvertTime(instante, fuso).DateTime;
        return (DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local));
    }

    internal static DateTimeOffset MeiaNoite(DateOnly data, TimeZoneInfo fuso) =>
        Instante(data, TimeOnly.MinValue, fuso);

    internal static DateTimeOffset Instante(DateOnly data, TimeOnly hora, TimeZoneInfo fuso)
    {
        DateTime local = data.ToDateTime(hora);
        if (fuso.IsInvalidTime(local))
        {
            local = EncontrarFimDaLacuna(local, fuso);
        }

        TimeSpan deslocamento = fuso.IsAmbiguousTime(local)
            ? fuso.GetAmbiguousTimeOffsets(local).Max()
            : fuso.GetUtcOffset(local);
        return new DateTimeOffset(local, deslocamento);
    }

    private static DateTime EncontrarFimDaLacuna(DateTime local, TimeZoneInfo fuso)
    {
        DateTime fim = local;
        do
        {
            fim = fim.AddMinutes(1);
        }
        while (fuso.IsInvalidTime(fim));
        return RefinarPrimeiroInstanteValido(local, fim, fuso);
    }

    private static DateTime RefinarPrimeiroInstanteValido(DateTime local, DateTime fim, TimeZoneInfo fuso)
    {
        long inicio = local.Ticks;
        long final = fim.Ticks;
        while (final - inicio > 1)
        {
            long meio = inicio + ((final - inicio) / 2);
            bool aindaNaLacuna = fuso.IsInvalidTime(new DateTime(meio));
            inicio = aindaNaLacuna ? meio : inicio;
            final = aindaNaLacuna ? final : meio;
        }

        return new DateTime(final);
    }
}
