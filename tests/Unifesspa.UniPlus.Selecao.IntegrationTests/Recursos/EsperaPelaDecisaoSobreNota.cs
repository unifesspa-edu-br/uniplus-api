namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine.Tracking;

internal static class EsperaPelaDecisaoSobreNota
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);

    internal static async Task ConsumindoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid julgamentoId, Func<Task> acao)
    {
        DecisaoConsumida consumida = new(julgamentoId);
        await host.Services.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports().DoNotAssertOnExceptionsDetected()
            .Timeout(Limite).WaitForCondition(consumida).ExecuteAndWaitAsync(_ => acao());
        consumida.IsCompleted().Should().BeTrue("a decisão do julgamento precisa ser consumida");
    }

    internal static async Task SemMensagemAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid julgamentoId, Func<Task> acao)
    {
        ITrackedSession sessao = await host.Services.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports()
            .DoNotAssertOnExceptionsDetected().Timeout(Limite).ExecuteAndWaitAsync(_ => acao());
        sessao.AllRecordsInOrder().Should().NotContain(registro =>
            registro.Envelope != null && registro.Envelope.Message is DecisaoDeRecursoSobreNotaEvent &&
            ((DecisaoDeRecursoSobreNotaEvent)registro.Envelope.Message).JulgamentoId == julgamentoId);
    }

    private sealed class DecisaoConsumida(Guid julgamentoId) : ITrackedCondition
    {
        private volatile bool _consumida;

        public void Record(EnvelopeRecord record)
        {
            if (record.MessageEventType == MessageEventType.MessageSucceeded
                && record.Envelope?.Message is DecisaoDeRecursoSobreNotaEvent mensagem
                && mensagem.JulgamentoId == julgamentoId)
                _consumida = true;
        }

        public bool IsCompleted() => _consumida;
    }
}
