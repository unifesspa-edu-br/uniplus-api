namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>Abre a transação antes do encaminhamento, para que as travas do processo e das bancas durem até a gravação.</summary>
internal sealed class TransacaoDoEncaminhamentoAsBancas : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(EncaminharConvocacaoAsBancas)))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(EncaminhamentoDaConvocacao));
        }
    }
}
