namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Domain.Events;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Wolverine.Runtime;
using Wolverine.Tracking;

internal static class EsperaPeloProcessoPublicado
{
    internal static async Task<ProcessoPublicadoEvent?> EsperarAsync(
        CascadingApiFactory api, Guid processoId, Func<Task> acao, TimeSpan espera) =>
        Evento(await RastrearAsync(api, processoId, acao, espera), processoId);

    internal static async Task<ITrackedSession> RastrearAsync(
        CascadingApiFactory api, Guid processoId, Func<Task> acao, TimeSpan espera)
    {
        IHost host = api.Services.GetRequiredService<IHost>();
        Guid nodeId = host.Services.GetRequiredService<IWolverineRuntime>().Options.UniqueNodeId;
        return await host.TrackActivity().IncludeExternalTransports().DoNotAssertOnExceptionsDetected()
            .Timeout(espera).WaitForCondition(new ProcessoRecebido(processoId, nodeId))
            .ExecuteAndWaitAsync(_ => acao());
    }

    internal static ProcessoPublicadoEvent? Evento(ITrackedSession sessao, Guid processoId) =>
        sessao.Executed.MessagesOf<ProcessoPublicadoEvent>()
            .FirstOrDefault(e => e.ProcessoSeletivoId == processoId);

    private sealed class ProcessoRecebido(Guid processoId, Guid nodeId) : ITrackedCondition
    {
        private volatile bool _recebido;

        public void Record(EnvelopeRecord record)
        {
            if (record.UniqueNodeId == nodeId
                && record.MessageEventType is MessageEventType.MessageSucceeded or MessageEventType.MessageFailed
                && record.Envelope?.Message is ProcessoPublicadoEvent evento
                && evento.ProcessoSeletivoId == processoId)
            {
                _recebido = true;
            }
        }

        public bool IsCompleted() => _recebido;
    }
}
