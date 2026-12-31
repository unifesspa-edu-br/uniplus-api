namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Abre a transação antes do aviso, para que a trava da sessão dure até o registro do pedido de e-mail e a saída da mensagem de
/// entrega.
/// </summary>
internal sealed class TransacaoDoAvisoDaSessao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(SessaoDoParticipanteDefinidaEvent)
            || c.MessageType == typeof(RefazerConvitesDasBancas)))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(SessaoAgendada));
        }
    }
}
