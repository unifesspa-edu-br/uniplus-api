namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InstantesNaGravacaoDaBancaTests
{
    private static readonly TimeSpan Fuso = TimeSpan.FromHours(-3);
    private static readonly DateTimeOffset ComFuso = new(2026, 12, 15, 10, 0, 0, Fuso);
    private static PessoaDaBanca Pessoa() => new("emissor-de-teste", "conta-de-teste");

    [Fact]
    public void EmUtc_InstanteComFuso_VaiParaUtcNoMesmoInstante()
    {
        DateTimeOffset normalizado = JanelaDeTempo.EmUtc(ComFuso)!.Value;
        normalizado.Offset.Should().Be(TimeSpan.Zero);
        normalizado.Should().Be(ComFuso);
        normalizado.Hour.Should().Be(13);
    }

    [Fact]
    public void EmUtc_DecimosDeMicrossegundo_SaoTruncados() =>
        JanelaDeTempo.EmUtc(ComFuso.AddTicks(7))!.Value.Ticks.Should().Be(JanelaDeTempo.EmUtc(ComFuso)!.Value.Ticks);

    [Fact]
    public void Designacao_VigenciaComFuso_GuardaUtc()
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, ComFuso, ComFuso.AddDays(1));
        designacao.VigenteDe.Offset.Should().Be(TimeSpan.Zero);
        designacao.VigenteAte!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Designacao_VigenciaQueSoDifereNoMicrossegundoSeguinte_ERecusada() =>
        FluentActions.Invoking(() => DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, ComFuso.AddTicks(1), ComFuso.AddTicks(2))).Should().Throw<ArgumentException>();

    [Fact]
    public void Designacao_AtoERevogacaoComFuso_GuardamUtc()
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, ComFuso, null);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), ComFuso);
        designacao.Revogar(Pessoa(), ComFuso.AddHours(1)).IsSuccess.Should().BeTrue();
        designacao.DesignadaEm!.Value.Offset.Should().Be(TimeSpan.Zero);
        designacao.RevogadaEm!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Periodo_ComFuso_GuardaUtcETruncaMicrossegundos()
    {
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(ComFuso, ComFuso.AddDays(1).AddTicks(5));
        periodo.Inicio.Offset.Should().Be(TimeSpan.Zero);
        periodo.Fim.Ticks.Should().Be(JanelaDeTempo.EmUtc(ComFuso.AddDays(1))!.Value.Ticks);
    }

    [Fact]
    public void Periodo_FimQueSoDifereNaCasaDosDecimosDeMicrossegundo_ERecusado() =>
        FluentActions.Invoking(() => PeriodoDaSubstituicao.Criar(ComFuso.AddTicks(1), ComFuso.AddTicks(2)))
            .Should().Throw<ArgumentException>();
}
