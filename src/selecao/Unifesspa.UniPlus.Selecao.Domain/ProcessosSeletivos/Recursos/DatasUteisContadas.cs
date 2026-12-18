namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Tempo;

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
        (DateOnly data, TimeOnly hora) = DiaCivilNoFuso.DataEHora(instante, dias.Fuso);
        return dias.EhUtil(data) ? instante : DiaCivilNoFuso.Instante(Proxima(data, dias), hora, dias.Fuso);
    }

    internal static DateTimeOffset Avancar(DateTimeOffset divulgacao, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        (DateOnly data, TimeOnly hora) = DiaCivilNoFuso.DataEHora(divulgacao, dias.Fuso);
        if (!dias.EhUtil(data))
        {
            data = Proxima(data, dias);
        }
        for (decimal indice = 0; indice < quantidade; indice++)
        {
            data = Proxima(data, dias);
        }
        return DiaCivilNoFuso.Instante(data, hora, dias.Fuso);
    }

    internal static DateTimeOffset FimDoUltimoDiaContado(DateTimeOffset inicio, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        DateOnly data = dias.Fuso.DiaCivilDe(inicio);
        for (decimal indice = 1; indice < quantidade; indice++)
        {
            data = Proxima(data, dias);
        }
        return DiaCivilNoFuso.MeiaNoite(data.AddDays(1), dias.Fuso);
    }
}
