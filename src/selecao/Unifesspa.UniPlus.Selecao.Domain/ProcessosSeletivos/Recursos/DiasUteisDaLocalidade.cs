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
    private readonly CoberturaDoCalendarioCongelada? _cobertura;
    private readonly TimeSpan _duracaoCoberta;

    private DiasUteisDaLocalidade(FrozenSet<DateOnly> datasNaoUteis, TimeZoneInfo fuso, CoberturaDoCalendarioCongelada? cobertura)
    {
        _datasNaoUteis = datasNaoUteis;
        Fuso = fuso;
        _cobertura = cobertura;
        _duracaoCoberta = cobertura is null ? TimeSpan.Zero : DuracaoDaCobertura(cobertura, fuso);
    }

    private static TimeSpan DuracaoDaCobertura(CoberturaDoCalendarioCongelada cobertura, TimeZoneInfo fuso)
    {
        DateTimeOffset inicio = cobertura.Inicio == DateOnly.MinValue ? DateTimeOffset.MinValue : DiaCivilNoFuso.MeiaNoite(cobertura.Inicio, fuso);
        DateTimeOffset fim = cobertura.Fim == DateOnly.MaxValue ? DateTimeOffset.MaxValue : DiaCivilNoFuso.MeiaNoite(cobertura.Fim.AddDays(1), fuso);
        return fim - inicio;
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
            .Where(dia => Aplica(dia, localidade.CodigoIbge, uf)).Select(dia => dia.Data).ToFrozenSet(), fuso, calendario.Cobertura);
    }

    /// <summary>Classifica a data civil como útil, não útil ou fora da cobertura.</summary>
    public SituacaoDaData Situacao(DateOnly data) => _cobertura?.Contem(data) != true
        ? SituacaoDaData.ForaDaCobertura
        : DiasDaSemanaNaoUteis.Contains(data.DayOfWeek) || _datasNaoUteis.Contains(data) ? SituacaoDaData.NaoUtil : SituacaoDaData.Util;

    internal bool Comporta(PrazoDoRecurso prazo) => prazo.Unidade == UnidadePrazo.Horas
        ? prazo.Valor <= (decimal)_duracaoCoberta.Ticks / TimeSpan.TicksPerHour
        : prazo.Valor <= (decimal)_duracaoCoberta.Ticks / TimeSpan.TicksPerHour / 24;

    private static bool Aplica(DiaNaoUtilCongelado dia, string codigoIbge, string? uf) => dia.Abrangencia switch
    {
        AbrangenciaDoDiaNaoUtil.Nacional or AbrangenciaDoDiaNaoUtil.Institucional => true,
        AbrangenciaDoDiaNaoUtil.Estadual => string.Equals(dia.Uf, uf, StringComparison.Ordinal),
        AbrangenciaDoDiaNaoUtil.Municipal => string.Equals(dia.MunicipioIbge, codigoIbge, StringComparison.Ordinal),
        _ => false,
    };
}
