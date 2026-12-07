namespace Unifesspa.UniPlus.Configuracao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Messaging;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

internal sealed class TransacaoDosArquivosDoModeloDeDocumento : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(container);
        foreach (HandlerChain chain in chains.Where(c => ReentregaDoResultadoDaVerificacaoDaConfiguracao.EhResultadoDaConfiguracao(c)
            || c.MessageType == typeof(ConfirmarEnvioDeArquivoDoModeloCommand)
            || c.MessageType == typeof(ConferirVerificacaoDoArquivoDoModelo)
            || c.MessageType == typeof(RetirarArquivoDoModeloCommand)))
        {
            TransacaoPelaEntidadeDoModulo.Aplicar(chain, rules, container, typeof(ModeloDeDocumento));
        }
    }
}
