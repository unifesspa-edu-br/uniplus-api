namespace Unifesspa.UniPlus.Infrastructure.Core.Messaging.Middleware;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using Wolverine.Persistence.Durability;
using Wolverine.Runtime;

/// <summary>Entrega ao responsável pelo pedido as mensagens produzidas pelo handler.</summary>
public static class EnvioAposConfirmacaoMiddleware
{
    public static async Task After(MessageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TransacaoDoPedidoComChave? transacao = TransacaoDoPedidoComChave.Atual;
        if (transacao is null)
        {
            return;
        }

        await ((IEnvelopeTransaction)transacao.Guardiao).PersistOutgoingAsync(context.Outstanding.ToArray()).ConfigureAwait(false);
        context.EnlistInOutbox(transacao.Guardiao);
        await context.ClearAllAsync().ConfigureAwait(false);
    }
}
