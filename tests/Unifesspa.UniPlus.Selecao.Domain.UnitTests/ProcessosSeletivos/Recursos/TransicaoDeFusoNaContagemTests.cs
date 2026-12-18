namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TransicaoDeFusoNaContagemTests
{
    [Fact]
    public void Calcular_DiaDeVinteETresHoras_ConsomeTempoReal()
    {
        DateTimeOffset inicio = new(2026, 3, 4, 0, 0, 0, TimeSpan.FromHours(-3));
        DiasUteisDaLocalidade dias = DadosDoPrazo.Dias(DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(inicio, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(24, UnidadePrazo.Horas), dias).Value!;
        Assert.Equal(new DateTimeOffset(2026, 3, 5, 1, 0, 0, TimeSpan.FromHours(-2)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(-2), periodo.FimExclusivo.Offset);
        Assert.Equal(1, periodo.FimExclusivo.Hour);
    }

    [Fact]
    public void Calcular_DiaDeVinteECincoHoras_ConsomeTempoReal()
    {
        DateTimeOffset inicio = new(2026, 11, 4, 0, 0, 0, TimeSpan.FromHours(-2));
        DiasUteisDaLocalidade dias = DadosDoPrazo.Dias(DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(inicio, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(24, UnidadePrazo.Horas), dias).Value!;
        Assert.Equal(new DateTimeOffset(2026, 11, 4, 23, 0, 0, TimeSpan.FromHours(-3)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(-3), periodo.FimExclusivo.Offset);
        Assert.Equal(23, periodo.FimExclusivo.Hour);
    }

    [Fact]
    public void Calcular_HoraInexistente_AvancaAoPrimeiroHorarioValido()
    {
        DateTimeOffset inicio = new(2026, 3, 3, 2, 30, 0, TimeSpan.FromHours(-3));
        DiasUteisDaLocalidade dias = DadosDoPrazo.Dias(DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(inicio, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(1, UnidadePrazo.DiasUteis), dias).Value!;
        Assert.Equal(new DateTimeOffset(2026, 3, 4, 3, 0, 0, TimeSpan.FromHours(-2)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(-2), periodo.FimExclusivo.Offset);
    }

    [Fact]
    public void Calcular_HoraRepetida_SelecionaPrimeiraOcorrencia()
    {
        DateTimeOffset inicio = new(2026, 11, 3, 1, 30, 0, TimeSpan.FromHours(-2));
        DiasUteisDaLocalidade dias = DadosDoPrazo.Dias(DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(inicio, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(1, UnidadePrazo.DiasUteis), dias).Value!;
        Assert.Equal(new DateTimeOffset(2026, 11, 4, 1, 30, 0, TimeSpan.FromHours(-2)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(-2), periodo.FimExclusivo.Offset);
    }
}
