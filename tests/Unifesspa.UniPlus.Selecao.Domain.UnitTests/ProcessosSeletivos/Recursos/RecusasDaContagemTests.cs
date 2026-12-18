namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecusasDaContagemTests
{
    [Fact]
    public void Calcular_ValorZero_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(new DateTimeOffset(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3)), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(0, UnidadePrazo.Horas), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_ValorNegativo_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(new DateTimeOffset(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3)), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(-1, UnidadePrazo.Horas), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_DiasFracionarios_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(new DateTimeOffset(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3)), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(1.5m, UnidadePrazo.DiasUteis), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_DiasCorridos_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(new DateTimeOffset(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3)), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(1, UnidadePrazo.Dias), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_UnidadeDesconhecida_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(new DateTimeOffset(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3)), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(1, (UnidadePrazo)99), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_DuracaoInferiorAMicrossegundo_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(new DateTimeOffset(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(-3)), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(0.00000000001m, UnidadePrazo.Horas), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_ConvencaoDesconhecida_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContagemDoPrazoDeRecurso.Calcular(DateTimeOffset.MinValue, (ConvencaoDeContagemDoPrazo)99, new(1, UnidadePrazo.Horas), DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_PrazoNulo_Recusa() =>
        Assert.Throws<ArgumentNullException>(() => ContagemDoPrazoDeRecurso.Calcular(DateTimeOffset.MinValue, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, null!, DadosDoPrazo.Dias()));

    [Fact]
    public void Calcular_CalendarioNulo_Recusa() =>
        Assert.Throws<ArgumentNullException>(() => ContagemDoPrazoDeRecurso.Calcular(DateTimeOffset.MinValue, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(1, UnidadePrazo.Horas), null!));
}
