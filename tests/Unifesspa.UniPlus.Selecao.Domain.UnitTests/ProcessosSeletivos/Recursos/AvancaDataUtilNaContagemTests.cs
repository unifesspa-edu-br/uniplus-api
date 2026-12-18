namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvancaDataUtilNaContagemTests
{
    [Fact]
    public void Calcular_SextaDoisDias_TerminaTercaNaMesmaHora()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new PrazoDoRecurso(2, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_DomingoEmDias_DeslocaInicioParaSegunda()
    {
        DateTimeOffset divulgacao = new(2026, 2, 8, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 9, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_QuarentaEOitoHoras_ContaDesdeEvento()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new PrazoDoRecurso(48, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_FeriadoMunicipalProprio_Avanca()
    {
        DateTimeOffset divulgacao = new(2026, 1, 7, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 9, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_FeriadoMunicipalDeOutraLocalidade_NaoAvanca()
    {
        DateTimeOffset divulgacao = new(2026, 1, 9, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 13, 18, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_DomingoEmHoras_MantemInicioNaDivulgacao()
    {
        DateTimeOffset divulgacao = new(2026, 2, 8, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(24, UnidadePrazo.Horas), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(divulgacao, periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }
}
