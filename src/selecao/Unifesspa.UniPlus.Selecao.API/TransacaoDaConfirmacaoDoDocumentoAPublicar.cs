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
    private static readonly Type[] TiposComTransacao =
    [
        typeof(ConfirmarEnvioDoDocumentoAPublicarCommand),
        typeof(IniciarEnvioDoAssinadoCommand),
        typeof(ConfirmarEnvioDoAssinadoCommand),
        typeof(IniciarAssinadoDaListaCommand),
        typeof(ConfirmarAssinadoDaListaCommand),
        typeof(ConferirVerificacaoDoDocumentoAPublicar),
    ];

    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(static c => TiposComTransacao.Contains(c.MessageType)
            || c.Handlers.Any(h => h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler))))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(DocumentoAPublicar));
        }
    }
}
