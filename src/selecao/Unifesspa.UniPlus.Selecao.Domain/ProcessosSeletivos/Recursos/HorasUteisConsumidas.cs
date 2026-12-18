namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class HorasUteisConsumidas
{
    internal static DateTimeOffset Calcular(DateTimeOffset inicio, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        decimal horas = prazo.Unidade == UnidadePrazo.DiasUteis ? prazo.Valor * 24 : prazo.Valor;
        long ticks = decimal.ToInt64(decimal.Truncate(horas * TimeSpan.TicksPerHour / 10) * 10);
        if (ticks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(prazo));
        }

        return Consumir(inicio, ticks, dias);
    }

    private static DateTimeOffset Consumir(DateTimeOffset inicio, long ticks, DiasUteisDaLocalidade dias)
    {
        while (true)
        {
            DateOnly data = dias.Fuso.DiaCivilDe(inicio);
            DateTimeOffset seguinte = DiaCivilNoFuso.MeiaNoite(data.AddDays(1), dias.Fuso);
            long disponiveis = dias.EhUtil(data) ? (seguinte - inicio).Ticks : 0;
            if (ticks <= disponiveis)
            {
                return TimeZoneInfo.ConvertTime(inicio.AddTicks(ticks), dias.Fuso);
            }

            ticks -= disponiveis;

            inicio = seguinte;
        }
    }
}
