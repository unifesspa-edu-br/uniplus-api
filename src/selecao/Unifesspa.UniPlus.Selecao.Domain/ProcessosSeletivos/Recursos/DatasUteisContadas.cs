namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class DatasUteisContadas
{
    internal static DateOnly Proxima(DateOnly data, DiasUteisDaLocalidade dias)
    {
        do
        {
            data = data.AddDays(1);
        }
        while (!dias.EhUtil(data));
        return data;
    }

    internal static DateTimeOffset AjustarInicio(DateTimeOffset instante, DiasUteisDaLocalidade dias)
    {
        DateTime local = TimeZoneInfo.ConvertTime(instante, dias.Fuso).DateTime;
        DateOnly data = DateOnly.FromDateTime(local);
        return dias.EhUtil(data) ? instante : DiaCivilNoFuso.Instante(Proxima(data, dias), TimeOnly.FromDateTime(local), dias.Fuso);
    }

    internal static DateTimeOffset Avancar(DateTimeOffset inicio, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        DateTime local = TimeZoneInfo.ConvertTime(inicio, dias.Fuso).DateTime;
        DateOnly data = DateOnly.FromDateTime(local);
        for (decimal indice = 0; indice < quantidade; indice++)
        {
            data = Proxima(data, dias);
        }
        return DiaCivilNoFuso.Instante(data, TimeOnly.FromDateTime(local), dias.Fuso);
    }

    internal static DateTimeOffset IncluirInicio(DateTimeOffset inicio, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        DateOnly data = DiaCivilNoFuso.Data(inicio, dias.Fuso);
        for (decimal indice = 1; indice < quantidade; indice++)
        {
            data = Proxima(data, dias);
        }
        return DiaCivilNoFuso.MeiaNoite(data.AddDays(1), dias.Fuso);
    }
}
