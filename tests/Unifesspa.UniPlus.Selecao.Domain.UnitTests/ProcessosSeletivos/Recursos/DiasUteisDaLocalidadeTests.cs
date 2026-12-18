namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

public sealed class DiasUteisDaLocalidadeTests
{
    [Fact] public void EhUtil_Sabado_NaoEhUtil() => Assert.False(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 3)));
    [Fact] public void EhUtil_Domingo_NaoEhUtil() => Assert.False(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 4)));
    [Fact] public void EhUtil_DiaNacional_NaoEhUtil() => Assert.False(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 5)));
    [Fact] public void EhUtil_DiaEstadualDaLocalidade_NaoEhUtil() => Assert.False(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 6)));
    [Fact] public void EhUtil_DiaDeOutroEstado_EhUtil() => Assert.True(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 7)));
    [Fact] public void EhUtil_DiaMunicipalDaLocalidade_NaoEhUtil() => Assert.False(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 8)));
    [Fact] public void EhUtil_DiaDeOutroMunicipio_EhUtil() => Assert.True(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 9)));
    [Fact] public void EhUtil_DiaInstitucional_NaoEhUtil() => Assert.False(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, 12)));

    [Theory]
    [InlineData(19)] // segunda-feira
    [InlineData(13)] // terça-feira
    [InlineData(14)] // quarta-feira
    [InlineData(15)] // quinta-feira
    [InlineData(16)] // sexta-feira
    public void EhUtil_DiaDeSemanaAusenteDoCalendario_EhUtil(int dia) =>
        Assert.True(DadosDoPrazo.Dias().EhUtil(new DateOnly(2026, 1, dia)));
}
