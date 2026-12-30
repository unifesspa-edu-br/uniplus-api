namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Repete o aviso que falhou, no próprio consumo e sem agendar mensagem, e depois o leva à fila de erros. As falhas esperadas
/// passam em segundos: banco indisponível por um momento ou sessão ocupada por quem a altera.
/// </summary>
internal sealed class ReentregaDoAvisoDaSessao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(SessaoDoParticipanteDefinidaEvent)))
        {
            chain.OnException<Exception>()
                .RetryWithCooldown(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15))
                .Then.MoveToErrorQueue();
        }
    }
}
