namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

/// <summary>Política de falha da mensagem que abre o julgamento do recurso recebido.</summary>
/// <remarks>
/// Sem uma regra que case, a primeira exceção manda a mensagem para a fila de erro, e o recurso fica sem julgamento. As falhas
/// prováveis se resolvem em segundos: a indisponibilidade momentânea do banco e a chave única violada por outra mensagem que
/// abriu o mesmo julgamento ao mesmo tempo. A regra vive aqui porque a Application não depende do Wolverine além dos atributos.
/// </remarks>
internal sealed class ReentregaDoRecursoApresentado : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);

        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(RecursoApresentadoEvent)))
        {
            chain.OnException<Exception>()
                .RetryWithCooldown(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5))
                .Then.MoveToErrorQueue();
        }
    }
}
