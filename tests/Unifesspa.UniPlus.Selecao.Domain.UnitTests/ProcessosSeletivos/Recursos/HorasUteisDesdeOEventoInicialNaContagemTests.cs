namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class HorasUteisDesdeOEventoInicialNaContagemTests
{
    [Fact]
    public void Calcular_QuintaQuarentaEOitoHoras_TerminaSegunda()
    {
        DateTimeOffset divulgacao = new(2026, 2, 5, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(48, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 9, 14, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_SextaQuarentaEOitoHoras_TerminaTerca()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(48, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_Domingo_ConsomeNoDiaUtilSeguinte()
    {
        DateTimeOffset divulgacao = new(2026, 2, 8, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(24, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_VinteEQuatroHoras_TerminaMeiaNoite()
    {
        DateTimeOffset divulgacao = new(2026, 2, 9, 0, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(24, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_TrintaHorasComFeriados_InterrompeConsumo()
    {
        DateTimeOffset divulgacao = new(2026, 1, 2, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(30, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_DoisDiasUteis_EquivalemAQuarentaEOitoHoras()
    {
        DateTimeOffset divulgacao = new(2026, 2, 5, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(2, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 9, 14, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_FracaoDeMicrossegundo_TruncaDuracao()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao.AddTicks(9), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(0.000000001m, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(divulgacao.AddTicks(30), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_TrintaHorasComFeriadoNaTerca_PulaOFeriado()
    {
        DateTimeOffset divulgacao = new(2026, 1, 5, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(30, UnidadePrazo.Horas), DadosDoPrazo.DiasComFeriadoNaTerca()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 7, 20, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }
}
