namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

public sealed class DiasUteisDaLocalidadeTests
{
    [Fact] public void Situacao_Sabado_NaoEhUtil() => Assert.Equal(SituacaoDaData.NaoUtil, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 3)));
    [Fact] public void Situacao_Domingo_NaoEhUtil() => Assert.Equal(SituacaoDaData.NaoUtil, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 4)));
    [Fact] public void Situacao_DiaNacional_NaoEhUtil() => Assert.Equal(SituacaoDaData.NaoUtil, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 5)));
    [Fact] public void Situacao_DiaEstadualDaLocalidade_NaoEhUtil() => Assert.Equal(SituacaoDaData.NaoUtil, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 6)));
    [Fact] public void Situacao_DiaDeOutroEstado_EhUtil() => Assert.Equal(SituacaoDaData.Util, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 7)));
    [Fact] public void Situacao_DiaMunicipalDaLocalidade_NaoEhUtil() => Assert.Equal(SituacaoDaData.NaoUtil, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 8)));
    [Fact] public void Situacao_DiaDeOutroMunicipio_EhUtil() => Assert.Equal(SituacaoDaData.Util, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 9)));
    [Fact] public void Situacao_DiaInstitucional_NaoEhUtil() => Assert.Equal(SituacaoDaData.NaoUtil, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, 12)));

    [Theory]
    [InlineData(19)] // segunda-feira
    [InlineData(13)] // terça-feira
    [InlineData(14)] // quarta-feira
    [InlineData(15)] // quinta-feira
    [InlineData(16)] // sexta-feira
    public void Situacao_DiaDeSemanaAusenteDoCalendario_EhUtil(int dia) =>
        Assert.Equal(SituacaoDaData.Util, DadosDoPrazo.Dias().Situacao(new DateOnly(2026, 1, dia)));
}
