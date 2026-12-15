namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PeriodoDaSubstituicaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 5, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(10);

    [Fact]
    public void Criar_PeriodoValido_GuardaLimites()
    {
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(Inicio, Fim);
        periodo.Inicio.Should().Be(Inicio);
        periodo.Fim.Should().Be(Fim);
        periodo.EstaVazio.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Criar_FimNaoPosterior_Recusa(int dias) =>
        FluentActions.Invoking(() => PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(dias))).Should().Throw<ArgumentException>();

    [Fact]
    public void AnteciparFim_DentroDoPeriodo_DevolveNovoPeriodo()
    {
        PeriodoDaSubstituicao original = PeriodoDaSubstituicao.Criar(Inicio, Fim);
        PeriodoDaSubstituicao antecipado = original.AnteciparFim(Inicio.AddDays(1));
        antecipado.Fim.Should().Be(Inicio.AddDays(1));
        original.Fim.Should().Be(Fim);
    }

    [Fact]
    public void AnteciparFim_AntesDoInicio_DevolvePeriodoVazio()
    {
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(Inicio, Fim).AnteciparFim(Inicio.AddDays(-1));
        periodo.EstaVazio.Should().BeTrue();
        periodo.Fim.Should().Be(Inicio);
        FluentActions.Invoking(() => periodo.AnteciparFim(Inicio)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AnteciparFim_NoFimOuDepois_Recusa()
    {
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(Inicio, Fim);
        FluentActions.Invoking(() => periodo.AnteciparFim(Fim)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => periodo.AnteciparFim(Fim.AddTicks(1))).Should().Throw<ArgumentException>();
    }
    [Fact]
    public void Sobrepoe_PeriodoVazioEmQualquerLado_NaoSobrepoe()
    {
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(Inicio, Fim);
        PeriodoDaSubstituicao vazio = periodo.AnteciparFim(Inicio.AddDays(1)).AnteciparFim(Inicio);
        periodo.Sobrepoe(vazio).Should().BeFalse();
        vazio.Sobrepoe(periodo).Should().BeFalse();
    }

    [Fact]
    public void Sobrepoe_LimitesEIntersecao_UsaIntervaloSemiaberto()
    {
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(Inicio, Fim);
        periodo.Sobrepoe(PeriodoDaSubstituicao.Criar(Fim, Fim.AddDays(1))).Should().BeFalse();
        periodo.Sobrepoe(PeriodoDaSubstituicao.Criar(Fim.AddTicks(-1), Fim.AddDays(1))).Should().BeTrue();
        periodo.EstaDentroDe(Inicio, Fim).Should().BeTrue();
        periodo.EstaDentroDe(Inicio.AddTicks(1), Fim).Should().BeFalse();
        periodo.TemEfeitoApos(Fim).Should().BeFalse();
    }

}
