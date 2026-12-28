namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>Os handlers que ligam o termo à verificação gravam na transação do módulo do termo, com as mensagens.</summary>
internal sealed class TransacaoDoTermoDaBanca : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(c => c.MessageType == typeof(ConferirVerificacaoDoTermo)
            || c.MessageType == typeof(IncluirPessoaNaPortariaCommand)
            || c.MessageType == typeof(TrocarTermoDaPessoaCommand)
            || c.MessageType == typeof(RetirarPessoaDaPortariaCommand)
            || c.Handlers.Any(h => h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoTermoHandler))))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(TermoAssinadoDaBanca));
        }
    }
}
