namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ExclusaoDoDiaInicialNaContagemTests
{
    [Fact]
    public void Calcular_SextaDoisDias_TerminaQuarta()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(2, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 11, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_SabadoUmDia_TerminaTerca()
    {
        DateTimeOffset divulgacao = new(2026, 2, 7, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_DomingoUmDia_TerminaTerca()
    {
        DateTimeOffset divulgacao = new(2026, 2, 8, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_SextaQuarentaEOitoHoras_TerminaQuarta()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(48, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 11, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_FeriadoNacional_AdiaInicio()
    {
        DateTimeOffset divulgacao = new(2026, 1, 2, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_TrintaHorasAposFeriados_InterrompeConsumo()
    {
        DateTimeOffset divulgacao = new(2026, 1, 2, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(30, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 9, 6, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_TrintaHorasComFeriadoNaTerca_PulaOFeriado()
    {
        DateTimeOffset divulgacao = new(2026, 1, 5, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(30, UnidadePrazo.Horas), DadosDoPrazo.DiasComFeriadoNaTerca()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 8, 6, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_FeriadosDaLocalidade_DefineInicioEFim()
    {
        DateTimeOffset divulgacao = new(2026, 1, 2, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(2, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 7, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }
}
