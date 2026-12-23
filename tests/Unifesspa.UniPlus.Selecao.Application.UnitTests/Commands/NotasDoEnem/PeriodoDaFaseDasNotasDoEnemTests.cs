namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

public sealed class PeriodoDaFaseDasNotasDoEnemTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(1);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConferirPeriodoDaFase_NosLimites_Aceita(int dias)
    {
        FaseCronograma fase = CriarFase(Inicio, Fim);
        ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(Escopo(fase), fase.Id, Inicio.AddDays(dias)).Should().BeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void ConferirPeriodoDaFase_ForaDosLimites_Recusa(int dias)
    {
        FaseCronograma fase = CriarFase(Inicio, Fim);
        ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(Escopo(fase), fase.Id, Inicio.AddDays(dias))!.Code.Should().Be(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConferirPeriodoDaFase_SemUmDosLimites_Recusa(bool semInicio)
    {
        FaseCronograma fase = CriarFase(semInicio ? null : Inicio, semInicio ? Fim : null);
        ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(Escopo(fase), fase.Id, Inicio)!.Code.Should().Be(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
    }

    [Fact]
    public void ConferirPeriodoDaFase_FaseInexistente_Recusa()
    {
        FaseCronograma fase = CriarFase(Inicio, Fim);
        ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(Escopo(fase), Guid.NewGuid(), Inicio)!.Code.Should().Be(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
    }

    private static EscopoDeNotasDoEnem Escopo(FaseCronograma fase) => new(Guid.NewGuid(), Guid.NewGuid(), "2025", Guid.NewGuid(), Configuracao([fase]), null, 1);

    private static FaseCronograma CriarFase(DateTimeOffset? inicio, DateTimeOffset? fim) => FaseCronograma.Criar(
        Chave("fase"), OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "NOTA_INEP", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, inicio, fim, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), []).Value!;
}
