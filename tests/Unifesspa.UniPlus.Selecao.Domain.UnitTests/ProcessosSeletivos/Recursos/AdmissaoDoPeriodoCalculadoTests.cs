namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AdmissaoDoPeriodoCalculadoTests
{
    [Theory]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, UnidadePrazo.DiasUteis, 2, 9, 0, 11, 0)]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, UnidadePrazo.Horas, 48, 9, 0, 11, 0)]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, UnidadePrazo.DiasUteis, 2, 6, 18, 10, 18)]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, UnidadePrazo.Horas, 48, 6, 18, 10, 18)]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil, UnidadePrazo.DiasUteis, 2, 6, 18, 10, 18)]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil, UnidadePrazo.Horas, 48, 6, 18, 10, 18)]
    public void Calcular_SeisCombinacoes_AdmiteAteUltimoMicrossegundo(ConvencaoDeContagemDoPrazo convencao, UnidadePrazo unidade, int valor, int diaInicio, int horaInicio, int diaFim, int horaFim)
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao.AddTicks(9), convencao, new(valor, unidade), DadosDoPrazo.Dias()).Value!;
        Assert.Equal(divulgacao, periodo.InicioDaAdmissao);
        Assert.Equal(new DateTimeOffset(2026, 2, diaInicio, horaInicio, 0, 0, TimeSpan.FromHours(-3)), periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, diaFim, horaFim, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
        Assert.True(periodo.Admite(divulgacao));
        Assert.True(periodo.Admite(periodo.FimExclusivo.AddTicks(-10)));
        Assert.False(periodo.Admite(periodo.FimExclusivo));
        Assert.Equal(0, periodo.InicioDaAdmissao.Ticks % 10);
        Assert.Equal(0, periodo.InicioDaContagem.Ticks % 10);
        Assert.Equal(0, periodo.FimExclusivo.Ticks % 10);
    }
}
