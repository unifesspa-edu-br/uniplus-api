namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CoberturaExtremaNaContagemTests
{
    [Theory]
    [InlineData(10, UnidadePrazo.DiasUteis)]
    [InlineData(100, UnidadePrazo.Horas)]
    public void Comporta_InicioExtremoECoberturaCurta_Recusa(int valor, UnidadePrazo unidade)
    {
        CoberturaDoCalendarioCongelada cobertura = CoberturaDoCalendarioCongelada.Criar(DateOnly.MinValue, new(1, 1, 2)).Value!;
        DiaNaoUtilCongelado feriado = DiaNaoUtilCongelado.Criar(new(1, 1, 2), "NACIONAL", null, null, null).Value!;
        CalendarioDiasUteisCongelado calendario = CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "1", cobertura, [feriado]).Value!;
        DiasUteisDaLocalidade dias = DiasUteisDaLocalidade.De(calendario, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, TimeZoneInfo.Utc);
        Assert.False(dias.Comporta(new(valor, unidade)));
    }

    [Fact]
    public void Calcular_FimExtremo_RespeitaDuracaoFinita()
    {
        DiasUteisDaLocalidade dias = DadosDoPrazo.DiasComCobertura(CoberturaDoCalendarioCongelada.Criar(new(2026, 1, 1), DateOnly.MaxValue).Value!, TimeZoneInfo.Utc);
        DateTimeOffset divulgacao = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.True(ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(1, UnidadePrazo.DiasUteis), dias).IsSuccess);
        CoberturaNaContagemTests.Recusado(ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new(decimal.MaxValue, UnidadePrazo.DiasUteis), dias));
    }

    [Theory]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, true)]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, true)]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil, true)]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, false)]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, false)]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil, false)]
    public void Calcular_CoberturaComExtremoRepresentavel_Aceita(ConvencaoDeContagemDoPrazo convencao, bool inicioExtremo)
    {
        DateOnly inicio = inicioExtremo ? DateOnly.MinValue : new(2026, 1, 1);
        DateOnly fim = inicioExtremo ? new(2026, 12, 31) : DateOnly.MaxValue;
        DiasUteisDaLocalidade dias = DadosDoPrazo.DiasComCobertura(CoberturaDoCalendarioCongelada.Criar(inicio, fim).Value!, TimeZoneInfo.Utc);
        Assert.True(ContagemDoPrazoDeRecurso.Calcular(new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero), convencao, new(1, UnidadePrazo.Horas), dias).IsSuccess);
    }

    [Fact]
    public void Calcular_FimForaDaCoberturaNormal_Recusa()
    {
        DiasUteisDaLocalidade dias = DadosDoPrazo.DiasComCobertura(CoberturaDoCalendarioCongelada.Criar(new(2026, 1, 1), new(2026, 12, 31)).Value!, TimeZoneInfo.Utc);
        CoberturaNaContagemTests.Recusado(ContagemDoPrazoDeRecurso.Calcular(new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(13, UnidadePrazo.Horas), dias));
    }
}
