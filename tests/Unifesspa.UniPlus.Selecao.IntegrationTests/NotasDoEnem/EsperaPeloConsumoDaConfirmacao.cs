namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Wolverine.Runtime;
using Wolverine.Tracking;
using Wolverine.Transports;

/// <summary>
/// Espera o host terminar de consumir, sem falha, a mensagem da confirmação do processo, inclusive quando o consumo não grava cálculo e
/// não deixa no banco nada por que esperar.
/// </summary>
internal static class EsperaPeloConsumoDaConfirmacao
{
    private static readonly Uri FilaDoCalculo = new("postgresql://selecao_calculo_da_classificacao/");
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);

    /// <summary>O consumidor da fila do cálculo no servidor, para parar o de um servidor que concorre com o do teste.</summary>
    internal static IListeningAgent ConsumidorDe(WebApplicationFactory<HostAssemblyMarker> host) =>
        host.Services.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(FilaDoCalculo)
            ?? throw new InvalidOperationException("O consumidor da fila do cálculo não foi encontrado.");

    /// <param name="acao">O que leva a mensagem a ser entregue.</param>
    internal static async Task ConsumindoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId, Func<Task> acao)
    {
        MensagemConsumida consumida = new(processoId);
        await host.Services.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports().DoNotAssertOnExceptionsDetected()
            .Timeout(Limite).WaitForCondition(consumida).ExecuteAndWaitAsync(_ => acao());
        consumida.IsCompleted().Should().BeTrue("a mensagem da confirmação precisa ser consumida");
    }

    private sealed class MensagemConsumida(Guid processoId) : ITrackedCondition
    {
        private volatile bool _consumida;

        public void Record(EnvelopeRecord record)
        {
            if (record.MessageEventType == MessageEventType.MessageSucceeded
                && record.Envelope?.Message is ImportacaoDasNotasConfirmada mensagem
                && mensagem.ProcessoSeletivoId == processoId)
            {
                _consumida = true;
            }
        }

        public bool IsCompleted() => _consumida;
    }
}
