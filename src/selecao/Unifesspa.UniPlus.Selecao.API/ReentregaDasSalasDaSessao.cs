namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

internal sealed class ReentregaDasSalasDaSessao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(AtualizarSalasDaSessao)
            || c.MessageType == typeof(RefazerConvitesDasBancas)))
        {
            chain.ExecutionTimeoutInSeconds = 180;
            chain.OnException<Exception>()
                .ScheduleRetry(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15))
                .Then.MoveToErrorQueue();
        }
    }
}
