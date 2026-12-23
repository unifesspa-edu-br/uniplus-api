namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Services;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Política de falha do cálculo da classificação que a confirmação da importação inicia. Sem regra, a primeira exceção manda a
/// mensagem à fila de erros. A falha provável é passageira (processo travado por outra operação, inscrição alterada, banco), e
/// insistir resolve.
/// </summary>
/// <remarks>
/// O tempo de uma execução é metade do prazo que a tela espera pelo cálculo, e o que o estoura é repetido uma vez só: as duas
/// execuções cabem no prazo. Sem reentrega agendada: na versão atual do Wolverine a mensagem agendada pode ficar presa na fila.
/// </remarks>
internal sealed class ReentregaDoCalculoDaClassificacao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);

        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(ImportacaoDasNotasConfirmada)))
        {
            chain.ExecutionTimeoutInSeconds = (int)(PrazoDoCalculoAposAConfirmacao.Duracao / 2).TotalSeconds;
            // Antes da regra geral: vale a primeira que reconhece a falha.
            chain.OnException<OperationCanceledException>().RetryOnce().Then.MoveToErrorQueue();
            chain.OnException<Exception>()
                .RetryWithCooldown(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5))
                .Then.MoveToErrorQueue();
        }
    }
}
