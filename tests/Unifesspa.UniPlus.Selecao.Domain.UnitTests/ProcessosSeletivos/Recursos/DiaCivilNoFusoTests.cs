namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

public sealed class DiaCivilNoFusoTests
{
    [Fact]
    public void Data_InstanteAntesDaMeiaNoiteLocal_RetornaDiaAnterior() =>
        Assert.Equal(new DateOnly(2026, 1, 1), DadosDoPrazo.Fuso().DiaCivilDe(new DateTimeOffset(2026, 1, 2, 2, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void Instante_HoraInexistente_UsaPrimeiraHoraValida() =>
        Assert.Equal(new TimeOnly(3, 0), TimeOnly.FromDateTime(DiaCivilNoFuso.Instante(new DateOnly(2026, 3, 1), new TimeOnly(2, 30), DadosDoPrazo.Fuso()).DateTime));

    [Fact]
    public void Instante_HoraRepetida_UsaPrimeiraOcorrencia() =>
        Assert.Equal(TimeSpan.FromHours(-2), DiaCivilNoFuso.Instante(new DateOnly(2026, 11, 1), new TimeOnly(1, 30), DadosDoPrazo.Fuso()).Offset);

    [Theory]
    [InlineData(3, 1, 23)]
    [InlineData(11, 1, 25)]
    public void MeiaNoite_DiaDeTransicao_RefleteDuracaoReal(int mes, int dia, int horas)
    {
        DateOnly data = new(2026, mes, dia);
        Assert.Equal(TimeSpan.FromHours(horas), DiaCivilNoFuso.MeiaNoite(data.AddDays(1), DadosDoPrazo.Fuso()) - DiaCivilNoFuso.MeiaNoite(data, DadosDoPrazo.Fuso()));
    }
}
