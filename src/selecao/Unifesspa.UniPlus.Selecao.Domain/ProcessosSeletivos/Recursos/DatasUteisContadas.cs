namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Tempo;

internal static class DatasUteisContadas
{
    internal static DateOnly? Proxima(DateOnly data, DiasUteisDaLocalidade dias)
    {
        do
        {
            data = data.AddDays(1);
        }
        while (dias.Situacao(data) == SituacaoDaData.NaoUtil);
        return dias.Situacao(data) == SituacaoDaData.Util ? data : null;
    }

    internal static DateTimeOffset? AjustarInicio(DateTimeOffset instante, DiasUteisDaLocalidade dias)
    {
        (DateOnly data, TimeOnly hora) = DiaCivilNoFuso.DataEHora(instante, dias.Fuso);
        if (dias.Situacao(data) == SituacaoDaData.Util)
        {
            return instante;
        }
        DateOnly? proxima = Proxima(data, dias);
        return proxima is null ? null : DiaCivilNoFuso.Instante(proxima.Value, hora, dias.Fuso);
    }

    internal static DateTimeOffset? Avancar(DateTimeOffset divulgacao, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        (DateOnly data, TimeOnly hora) = DiaCivilNoFuso.DataEHora(divulgacao, dias.Fuso);
        DateOnly? dataInicial = dias.Situacao(data) == SituacaoDaData.Util ? data : Proxima(data, dias);
        if (dataInicial is null)
        {
            return null;
        }
        DateOnly? final = AvancarDias(dataInicial.Value, quantidade, dias);
        return final is null ? null : DiaCivilNoFuso.Instante(final.Value, hora, dias.Fuso);
    }

    private static DateOnly? AvancarDias(DateOnly data, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        for (decimal indice = 0; indice < quantidade; indice++)
        {
            DateOnly? proxima = Proxima(data, dias);
            if (proxima is null)
            {
                return null;
            }
            data = proxima.Value;
        }
        return data;
    }

    internal static DateTimeOffset? FimDoUltimoDiaContado(DateTimeOffset inicio, decimal quantidade, DiasUteisDaLocalidade dias)
    {
        DateOnly data = dias.Fuso.DiaCivilDe(inicio);
        for (decimal indice = 1; indice < quantidade; indice++)
        {
            DateOnly? proxima = Proxima(data, dias);
            if (proxima is null)
            {
                return null;
            }
            data = proxima.Value;
        }
        return DiaCivilNoFuso.MeiaNoite(data.AddDays(1), dias.Fuso);
    }
}
