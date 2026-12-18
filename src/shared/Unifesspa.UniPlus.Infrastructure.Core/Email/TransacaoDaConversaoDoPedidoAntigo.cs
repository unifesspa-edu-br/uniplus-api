namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

internal sealed class TransacaoDaConversaoDoPedidoAntigo : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        foreach (HandlerChain chain in chains.Where(c => c.Handlers.Any(h => h.HandlerType == typeof(ConversaoDoPedidoAntigoDeEmail))))
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(PedidoDeEmail));
    }
}
