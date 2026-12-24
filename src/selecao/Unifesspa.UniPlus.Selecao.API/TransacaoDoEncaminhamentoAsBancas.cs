namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Abre a transação antes do encaminhamento e da conferência dos pendentes, para que as travas durem até a gravação e a saída das mensagens.
/// </summary>
internal sealed class TransacaoDoEncaminhamentoAsBancas : IHandlerPolicy
{
    private static readonly HashSet<Type> Mensagens = [typeof(EncaminharConvocacaoAsBancas), typeof(ConferirEncaminhamentosPendentesCommand)];

    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(static c => Mensagens.Contains(c.MessageType)))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(EncaminhamentoDaConvocacao));
        }
    }
}
