namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;

/// <summary>
/// Depois de armado, segura a primeira transação que gravar uma chamada, com as linhas já escritas e ainda sem confirmação.
/// </summary>
/// <remarks>
/// A retenção é na gravação porque o pedido com chave de repetição confirma direto na transação do banco, por onde os
/// interceptores de transação do EF não passam.
/// </remarks>
internal sealed class RetencaoAposGravarAChamada : SaveChangesInterceptor
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);

    private readonly TaskCompletionSource<int> _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _armada;

    public void Armar() => Volatile.Write(ref _armada, 1);

    /// <summary>Espera a chamada ser gravada e devolve o processo do banco que segura a transação.</summary>
    public Task<int> AguardarRetidaAsync() => _retida.Task.WaitAsync(Limite);

    public void Liberar() => _liberada.TrySetResult();

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context!.ChangeTracker.Entries<Chamada>().Any() && Interlocked.Exchange(ref _armada, 0) == 1)
        {
            _retida.TrySetResult(((NpgsqlConnection)eventData.Context.Database.GetDbConnection()).ProcessID);
            await _liberada.Task.WaitAsync(Limite, cancellationToken);
        }

        return result;
    }
}
