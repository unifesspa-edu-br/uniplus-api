namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FeriadosNaContagemTests
{
    [Fact]
    public void Calcular_Nacional_AdiaContagem()
    {
        DateTimeOffset divulgacao = new(2026, 1, 2, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_EstadualDaMesmaUf_AdiaContagem()
    {
        DateTimeOffset divulgacao = new(2026, 1, 5, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_EstadualDeOutraUf_NaoAdiaContagem()
    {
        DateTimeOffset divulgacao = new(2026, 1, 6, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_MunicipalProprio_AdiaContagem()
    {
        DateTimeOffset divulgacao = new(2026, 1, 7, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_MunicipalDeOutraLocalidade_NaoAdiaContagem()
    {
        DateTimeOffset divulgacao = new(2026, 1, 8, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_Institucional_AdiaContagem()
    {
        DateTimeOffset divulgacao = new(2026, 1, 9, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 14, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }

    [Fact]
    public void Calcular_DataAusente_ContaComoUtil()
    {
        DateTimeOffset divulgacao = new(2026, 1, 13, 14, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
    }
}
