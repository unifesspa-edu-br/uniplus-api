namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Messaging;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Selecao.API;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

/// <summary>A falha ao abrir o julgamento é repetida três vezes em segundos, e nenhuma outra mensagem ganha essa regra.</summary>
public sealed class ReentregaDoRecursoApresentadoTests
{
    [Fact(DisplayName = "Só o recurso recebido repete a falha três vezes, sem reagendar, antes de ir para a fila de erro")]
    public async Task SoORecursoRecebido_RepeteTresVezes()
    {
        using IHost host = Host.CreateDefaultBuilder().UseWolverine(static opcoes =>
        {
            opcoes.Discovery.DisableConventionalDiscovery().IncludeType(typeof(TratadorDeMensagensDaReentrega));
            opcoes.Policies.Add<ReentregaDoRecursoApresentado>();
        }).Build();
        await host.StartAsync();
        HandlerGraph grafo = host.Services.GetRequiredService<HandlerGraph>();

        ConferirARepeticao(FalhasDe<RecursoApresentadoEvent>(grafo));
        FalhasDe<ProcessoPublicadoEvent>(grafo).Should().BeEmpty();

        await host.StopAsync();
    }

    private static void ConferirARepeticao(FailureRuleCollection falhas)
    {
        FailureRule regra = falhas.Should().ContainSingle().Subject;

        regra.Match.Matches(new TimeoutException()).Should().BeTrue();
        regra.Select(static acao => acao.Describe()).Should().Equal(
            "Retry inline with a delay of 00:00:00.2000000", "Retry inline with a delay of 00:00:01",
            "Retry inline with a delay of 00:00:05", "Move to error queue");
    }

    private static FailureRuleCollection FalhasDe<TMensagem>(HandlerGraph grafo)
    {
        HandlerChain? cadeia = grafo.ChainFor<TMensagem>();
        Assert.NotNull(cadeia);
        return cadeia.Failures;
    }
}

public static class TratadorDeMensagensDaReentrega
{
    public static void Handle(RecursoApresentadoEvent recebido) => ArgumentNullException.ThrowIfNull(recebido);

    public static void Handle(ProcessoPublicadoEvent publicado) => ArgumentNullException.ThrowIfNull(publicado);
}
