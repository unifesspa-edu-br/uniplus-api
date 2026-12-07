namespace Unifesspa.UniPlus.Configuracao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

internal sealed class ReentregaDoResultadoDaVerificacaoDaConfiguracao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(EhResultadoDaConfiguracao))
            ReentregaDoResultadoDaVerificacao.Configurar(chain);
    }

    internal static bool EhResultadoDaConfiguracao(HandlerChain chain) =>
        chain.MessageType == typeof(ResultadoDaVerificacaoDeArquivo)
        && chain.Handlers.Any(h => h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoArquivoDoModeloHandler));
}
