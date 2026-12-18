namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class HorasUteisConsumidas
{
    internal static DateTimeOffset? Calcular(DateTimeOffset inicio, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        decimal horas = prazo.Unidade == UnidadePrazo.DiasUteis ? prazo.Valor * 24 : prazo.Valor;
        long ticks = decimal.ToInt64(decimal.Truncate(horas * TimeSpan.TicksPerHour / 10) * 10);
        if (ticks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(prazo));
        }

        return Consumir(inicio, ticks, dias);
    }

    private static DateTimeOffset? Consumir(DateTimeOffset inicio, long ticks, DiasUteisDaLocalidade dias)
    {
        while (true)
        {
            (DateTimeOffset Seguinte, long Disponiveis)? dia = DiaDaContagem(inicio, dias);
            if (dia is null)
            {
                return null;
            }
            if (ticks <= dia.Value.Disponiveis)
            {
                return TimeZoneInfo.ConvertTime(inicio.AddTicks(ticks), dias.Fuso);
            }
            ticks -= dia.Value.Disponiveis;
            inicio = dia.Value.Seguinte;
        }
    }

    private static (DateTimeOffset Seguinte, long Disponiveis)? DiaDaContagem(DateTimeOffset inicio, DiasUteisDaLocalidade dias)
    {
        DateOnly data = dias.Fuso.DiaCivilDe(inicio);
        SituacaoDaData situacao = dias.Situacao(data);
        if (situacao == SituacaoDaData.ForaDaCobertura)
        {
            return null;
        }
        DateTimeOffset seguinte = DiaCivilNoFuso.MeiaNoite(data.AddDays(1), dias.Fuso);
        return (seguinte, situacao == SituacaoDaData.Util ? (seguinte - inicio).Ticks : 0);
    }
}
