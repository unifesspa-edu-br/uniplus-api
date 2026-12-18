namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CoberturaNaContagemTests
{
    private static DiasUteisDaLocalidade Dias => DadosDoPrazo.DiasComCobertura(
        CoberturaDoCalendarioCongelada.Criar(new(2026, 1, 1), new(2026, 12, 31)).Value!, TimeZoneInfo.Utc);

    [Theory]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial)]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial)]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil)]
    public void Calcular_DivulgacaoAntesDaCobertura_Recusa(ConvencaoDeContagemDoPrazo convencao) =>
        Recusado(ContagemDoPrazoDeRecurso.Calcular(new(2025, 12, 31, 0, 0, 0, TimeSpan.Zero), convencao, new(1, UnidadePrazo.Horas), Dias));

    [Fact]
    public void Calcular_FimAposCobertura_Recusa() =>
        Recusado(ContagemDoPrazoDeRecurso.Calcular(new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(13, UnidadePrazo.Horas), Dias));

    [Fact]
    public void Calcular_CoberturaNula_Recusa() =>
        Recusado(ContagemDoPrazoDeRecurso.Calcular(new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(1, UnidadePrazo.Horas), DadosDoPrazo.DiasComCobertura(null, TimeZoneInfo.Utc)));

    [Fact]
    public void Calcular_UltimoDiaExato_Aceita()
    {
        Result<PeriodoDoPrazoDeRecurso> resultado = ContagemDoPrazoDeRecurso.Calcular(new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(1, UnidadePrazo.DiasUteis), Dias);
        Assert.True(resultado.IsSuccess);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), resultado.Value!.FimExclusivo);
    }

    [Fact]
    public void Calcular_ExclusaoNoUltimoDia_Recusa() =>
        Recusado(ContagemDoPrazoDeRecurso.Calcular(new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(1, UnidadePrazo.DiasUteis), Dias));

    [Fact]
    public void Calcular_MeiaNoiteSeguinte_AceitaMasMicrossegundoAlemRecusa()
    {
        DateTimeOffset inicio = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
        ConvencaoDeContagemDoPrazo convencao = ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial;
        Assert.True(ContagemDoPrazoDeRecurso.Calcular(inicio, convencao, new(24, UnidadePrazo.Horas), Dias).IsSuccess);
        Recusado(ContagemDoPrazoDeRecurso.Calcular(inicio, convencao, new(24.000000000277777777777777778m, UnidadePrazo.Horas), Dias));
    }

    [Theory]
    [InlineData(UnidadePrazo.Horas)]
    [InlineData(UnidadePrazo.DiasUteis)]
    public void Calcular_PrazoMaximo_Recusa(UnidadePrazo unidade) =>
        Recusado(ContagemDoPrazoDeRecurso.Calcular(new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(decimal.MaxValue, unidade), Dias));

    internal static void Recusado(Unifesspa.UniPlus.Kernel.Results.Result<PeriodoDoPrazoDeRecurso> resultado)
    {
        Assert.False(resultado.IsSuccess);
        Assert.Equal("uniplus.selecao.recurso.calendario_sem_cobertura", Assert.Single(resultado.Errors).Error.Code);
    }
}
