namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;

using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

internal sealed class TransacaoDaConfirmacaoDoDocumentoAPublicar : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(c => (c.MessageType == typeof(ConfirmarEnvioDoDocumentoAPublicarCommand)
            || c.MessageType == typeof(IniciarEnvioDoAssinadoCommand)
            || c.MessageType == typeof(ConfirmarEnvioDoAssinadoCommand)
            || c.MessageType == typeof(ConferirVerificacaoDoDocumentoAPublicar)
            || c.Handlers.Any(h => h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler)))))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(DocumentoAPublicar));
        }
    }
}
