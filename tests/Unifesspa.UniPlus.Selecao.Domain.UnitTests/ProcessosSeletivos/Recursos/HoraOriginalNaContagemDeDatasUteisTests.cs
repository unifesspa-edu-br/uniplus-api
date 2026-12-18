namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class HoraOriginalNaContagemDeDatasUteisTests
{
    [Fact]
    public void Calcular_DivulgacaoEmFeriadoAntesDoSalto_PreservaHoraOriginalNoFim()
    {
        DiaNaoUtilCongelado feriado = DiaNaoUtilCongelado.Criar(new DateOnly(2026, 3, 3), "NACIONAL", null, null, null).Value!;
        CalendarioDiasUteisCongelado calendario = CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "1", DadosDoPrazo.Cobertura, [feriado]).Value!;
        LocalidadeRegente localidade = LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!;
        DiasUteisDaLocalidade dias = DiasUteisDaLocalidade.De(calendario, localidade, DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        DateTimeOffset divulgacao = new(2026, 3, 3, 2, 30, 0, TimeSpan.FromHours(-3));
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(1, UnidadePrazo.DiasUteis), dias).Value!;
        Assert.True(periodo.InicioDaContagem.EqualsExact(new DateTimeOffset(2026, 3, 4, 3, 0, 0, TimeSpan.FromHours(-2))));
        Assert.True(periodo.FimExclusivo.EqualsExact(new DateTimeOffset(2026, 3, 5, 2, 30, 0, TimeSpan.FromHours(-2))));
    }

    [Theory]
    [InlineData(1, 4, 3, 0)]
    [InlineData(2, 5, 2, 30)]
    public void Calcular_DivulgacaoUtilAntesDoSalto_ResolveHoraApenasNoDestino(int quantidade, int dia, int hora, int minuto)
    {
        DateTimeOffset divulgacao = new(2026, 3, 3, 2, 30, 0, TimeSpan.FromHours(-3));
        DiasUteisDaLocalidade dias = DadosDoPrazo.Dias(DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(quantidade, UnidadePrazo.DiasUteis), dias).Value!;
        Assert.True(periodo.InicioDaContagem.EqualsExact(divulgacao));
        Assert.True(periodo.FimExclusivo.EqualsExact(new DateTimeOffset(2026, 3, dia, hora, minuto, 0, TimeSpan.FromHours(-2))));
    }

    [Fact]
    public void Calcular_HoraRepetidaNoDestino_EscolhePrimeiraOcorrencia()
    {
        DateTimeOffset divulgacao = new(2026, 11, 3, 1, 30, 0, TimeSpan.FromHours(-2));
        DiasUteisDaLocalidade dias = DadosDoPrazo.Dias(DadosDoPrazo.FusoComTransicoesEmDiasUteis());
        PeriodoDoPrazoDeRecurso periodo = ContagemDoPrazoDeRecurso.Calcular(divulgacao, ConvencaoDeContagemDoPrazo.AvancaDataUtil, new(1, UnidadePrazo.DiasUteis), dias).Value!;
        Assert.True(periodo.FimExclusivo.EqualsExact(new DateTimeOffset(2026, 11, 4, 1, 30, 0, TimeSpan.FromHours(-2))));
    }
}
