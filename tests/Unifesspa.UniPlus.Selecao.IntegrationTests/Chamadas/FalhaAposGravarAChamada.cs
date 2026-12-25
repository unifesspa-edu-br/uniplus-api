namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;

/// <summary>Depois de armada, derruba a primeira gravação de uma chamada, com todas as linhas já escritas e sem confirmação.</summary>
internal sealed class FalhaAposGravarAChamada : SaveChangesInterceptor
{
    private int _armada;

    public void Armar() => Volatile.Write(ref _armada, 1);

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        return eventData.Context!.ChangeTracker.Entries<Chamada>().Any() && Interlocked.Exchange(ref _armada, 0) == 1
            ? throw new InvalidOperationException("Falha provocada depois de escrever a chamada e o ato.")
            : ValueTask.FromResult(result);
    }
}
