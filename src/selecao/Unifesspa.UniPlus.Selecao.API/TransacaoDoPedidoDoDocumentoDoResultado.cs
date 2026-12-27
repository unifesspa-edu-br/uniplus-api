namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Abre a transação antes do pedido do documento do resultado, para que as travas durem até a gravação do documento e da mensagem que manda
/// gerá-lo. O handler só recebe serviços, e por isso o Wolverine não abriria a transação sozinho.
/// </summary>
internal sealed class TransacaoDoPedidoDoDocumentoDoResultado : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(PedirDocumentoDoResultadoCommand)))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(DocumentoDoResultado));
        }
    }
}
