namespace Unifesspa.UniPlus.Configuracao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

internal sealed class ReentregaDaCopiaDoModelo : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(ModeloDeDocumentoAtivadoEvent) || c.MessageType == typeof(ArquivoDoModeloConfirmadoEvent)))
            chain.OnException<Exception>().ScheduleRetry(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)).Then.MoveToErrorQueue();
    }
}
