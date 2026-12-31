namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.API;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed class FilaDasSalasDaSessaoTests
{
    [Fact]
    public void AgendarSalasDaSessao_ComData_AgendaParaADataInformada()
    {
        DateTimeOffset data = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        Envelope envelope = new(new AtualizarSalasDaSessao(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()) { NaoAntesDe = data });
        SelecaoMessagingRegistration.AgendarSalasDaSessao(envelope);
        Assert.Equal(data, envelope.ScheduledTime);
    }

    [Fact]
    public void AgendarSalasDaSessao_SemData_NaoAgenda()
    {
        Envelope envelope = new(new AtualizarSalasDaSessao(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        SelecaoMessagingRegistration.AgendarSalasDaSessao(envelope);
        Assert.Null(envelope.ScheduledTime);
    }

    [Fact]
    public void Apply_MensagemDasSalas_DefinePrazoEReentregas()
    {
        HandlerChain cadeia = new(typeof(AtualizarSalasDaSessao), null!);
        new ReentregaDasSalasDaSessao().Apply([cadeia], null!, null!);
        Assert.Equal(180, cadeia.ExecutionTimeoutInSeconds);
        FailureRule regra = Assert.Single(cadeia.Failures);
        Assert.True(regra.Match.Matches(new InvalidOperationException()));
        Assert.Equal(4, regra.Count());
        Assert.Equal("Move to error queue", regra.Last().Describe());
    }
}
