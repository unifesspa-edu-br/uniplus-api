namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PrazosDeEnvioDosFormulariosSituacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(1);

    [Theory(DisplayName = "O prazo abre no instante do início, continua aberto no do fim e depois se encerra")]
    [InlineData(-10, SituacaoDoPrazoDeEnvio.NaoAberto)]
    [InlineData(0, SituacaoDoPrazoDeEnvio.Aberto)]
    [InlineData(864000000000, SituacaoDoPrazoDeEnvio.Aberto)]
    [InlineData(864000000010, SituacaoDoPrazoDeEnvio.Encerrado)]
    public void Situacao_NasPontas(long ticks, SituacaoDoPrazoDeEnvio esperada)
    {
        JanelaDeTempo prazo = new(Inicio, Fim);
        DateTimeOffset agora = Inicio.AddTicks(ticks);

        PrazosDeEnvioDosFormularios.Situacao(prazo, agora).Should().Be(esperada);
        (PrazosDeEnvioDosFormularios.RecusaDoEnvio(prazo, agora, TimeZoneInfo.Utc) is null)
            .Should().Be(esperada == SituacaoDoPrazoDeEnvio.Aberto);
    }

    [Theory(DisplayName = "O prazo sem início ou sem fim ainda não abriu, e o envio é recusado")]
    [InlineData(true)]
    [InlineData(false)]
    public void Situacao_PrazoIncompleto_NaoAberto(bool semInicio)
    {
        JanelaDeTempo prazo = new(semInicio ? null : Inicio, semInicio ? Fim : null);

        PrazosDeEnvioDosFormularios.Situacao(prazo, Inicio).Should().Be(SituacaoDoPrazoDeEnvio.NaoAberto);
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(prazo, Inicio, TimeZoneInfo.Utc).Should().NotBeNull();
    }
}
