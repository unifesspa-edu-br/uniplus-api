namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Commands.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>Abre a transação antes do aviso: o pedido de e-mail e a saída da mensagem de entrega saem juntos.</summary>
internal sealed class TransacaoDoAvisoDaPreAnalise : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(AvisarPreAnalisesSemConclusaoCommand)))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(AvaliacaoDaConvocacao));
        }
    }
}
