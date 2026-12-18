namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Dias úteis de uma localidade segundo o calendário congelado.</summary>
public sealed record DiasUteisDaLocalidade
{
    private static readonly FrozenSet<DayOfWeek> DiasDaSemanaNaoUteis =
        new[] { DayOfWeek.Saturday, DayOfWeek.Sunday }.ToFrozenSet();
    private readonly FrozenSet<DateOnly> _datasNaoUteis;

    private DiasUteisDaLocalidade(FrozenSet<DateOnly> datasNaoUteis, TimeZoneInfo fuso)
    {
        _datasNaoUteis = datasNaoUteis;
        Fuso = fuso;
    }

    /// <summary>Fuso usado para determinar as datas civis.</summary>
    public TimeZoneInfo Fuso { get; }

    /// <summary>Prepara as datas não úteis aplicáveis à localidade.</summary>
    public static DiasUteisDaLocalidade De(CalendarioDiasUteisCongelado calendario, LocalidadeRegente localidade, TimeZoneInfo fuso)
    {
        ArgumentNullException.ThrowIfNull(calendario);
        ArgumentNullException.ThrowIfNull(localidade);
        ArgumentNullException.ThrowIfNull(fuso);
        string? uf = ReferenciaCidadeGeo.UfDoCodigoIbge(localidade.CodigoIbge);
        return new DiasUteisDaLocalidade(calendario.DiasNaoUteis
            .Where(dia => Aplica(dia, localidade.CodigoIbge, uf)).Select(dia => dia.Data).ToFrozenSet(), fuso);
    }

    /// <summary>Informa se a data civil é útil.</summary>
    public bool EhUtil(DateOnly data) => !DiasDaSemanaNaoUteis.Contains(data.DayOfWeek) && !_datasNaoUteis.Contains(data);

    private static bool Aplica(DiaNaoUtilCongelado dia, string codigoIbge, string? uf) => dia.Abrangencia switch
    {
        AbrangenciaDoDiaNaoUtil.Nacional or AbrangenciaDoDiaNaoUtil.Institucional => true,
        AbrangenciaDoDiaNaoUtil.Estadual => string.Equals(dia.Uf, uf, StringComparison.Ordinal),
        AbrangenciaDoDiaNaoUtil.Municipal => string.Equals(dia.MunicipioIbge, codigoIbge, StringComparison.Ordinal),
        _ => false,
    };
}
