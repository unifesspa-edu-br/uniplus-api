namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FusoComDeslocamentoPositivoNaContagemTests
{
    [Fact]
    public void Calcular_ExcluiSabadoLocalQueAindaESextaEmUtc_IniciaNaSegunda()
    {
        DateTimeOffset divulgacao = new(2026, 2, 7, 1, 0, 0, TimeSpan.FromHours(9));
        DiasUteisDaLocalidade dias = CriarDiasUteis();
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(
            divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), dias).Value!;

        Assert.Equal(new DateTimeOffset(2026, 2, 6, 16, 0, 0, TimeSpan.Zero), divulgacao.ToUniversalTime());
        Assert.Equal(new DateTimeOffset(2026, 2, 9, 0, 0, 0, TimeSpan.FromHours(9)), periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(9)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(9), periodo.InicioDaContagem.Offset);
        Assert.Equal(TimeSpan.FromHours(9), periodo.FimExclusivo.Offset);
    }

    [Fact]
    public void Calcular_ExcluiSegundaLocalQueAindaEDomingoEmUtc_IniciaNaTerca()
    {
        DateTimeOffset divulgacao = new(2026, 2, 9, 0, 30, 0, TimeSpan.FromHours(9));
        DiasUteisDaLocalidade dias = CriarDiasUteis();
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(
            divulgacao, ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, new PrazoDoRecurso(1, UnidadePrazo.DiasUteis), dias).Value!;

        Assert.Equal(new DateTimeOffset(2026, 2, 8, 15, 30, 0, TimeSpan.Zero), divulgacao.ToUniversalTime());
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.FromHours(9)), periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, 11, 0, 0, 0, TimeSpan.FromHours(9)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(9), periodo.InicioDaContagem.Offset);
        Assert.Equal(TimeSpan.FromHours(9), periodo.FimExclusivo.Offset);
    }

    [Fact]
    public void Calcular_AvancaDoisDiasUteisDesdeSexta_PreservaHorarioNaTerca()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 23, 30, 0, TimeSpan.FromHours(9));
        DiasUteisDaLocalidade dias = CriarDiasUteis();
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(
            divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new PrazoDoRecurso(2, UnidadePrazo.DiasUteis), dias).Value!;

        Assert.Equal(divulgacao, periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 23, 30, 0, TimeSpan.FromHours(9)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(9), periodo.FimExclusivo.Offset);
    }

    [Fact]
    public void Calcular_QuarentaEOitoHorasUteisDesdeSexta_ContinuaAposFimDeSemana()
    {
        DateTimeOffset divulgacao = new(2026, 2, 6, 18, 0, 0, TimeSpan.FromHours(9));
        DiasUteisDaLocalidade dias = CriarDiasUteis();
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(
            divulgacao, ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new PrazoDoRecurso(48, UnidadePrazo.Horas), dias).Value!;

        Assert.Equal(divulgacao, periodo.InicioDaContagem);
        Assert.Equal(new DateTimeOffset(2026, 2, 10, 18, 0, 0, TimeSpan.FromHours(9)), periodo.FimExclusivo);
        Assert.Equal(TimeSpan.FromHours(9), periodo.FimExclusivo.Offset);
    }

    private static DiasUteisDaLocalidade CriarDiasUteis()
    {
        TimeZoneInfo fuso = TimeZoneInfo.CreateCustomTimeZone("Fictício positivo", TimeSpan.FromHours(9), "Fictício positivo", "Fictício positivo");
        return DadosDoPrazo.Dias(fuso);
    }
}
