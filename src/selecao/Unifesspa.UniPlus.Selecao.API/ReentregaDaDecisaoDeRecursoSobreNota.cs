namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

internal sealed class ReentregaDaDecisaoDeRecursoSobreNota : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(DecisaoDeRecursoSobreNotaEvent)))
        {
            chain.OnException<Exception>()
                .RetryWithCooldown([.. PrazosDaAplicacaoDaNota.Repeticoes])
                .Then.MoveToErrorQueue();
        }
    }
}
