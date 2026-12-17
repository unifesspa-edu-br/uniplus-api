namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class RetencaoDaConfirmacaoDaComposicao : ISaveChangesInterceptor
{
    private readonly TaskCompletionSource<int> _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Guid _bancaId;
    private int _armada;

    internal void Armar(Guid bancaId)
    {
        _bancaId = bancaId;
        Volatile.Write(ref _armada, 1);
    }

    internal Task<int> AguardarRetidaAsync() => _retida.Task.WaitAsync(TimeSpan.FromSeconds(20));

    internal void Liberar() => _liberada.TrySetResult();

    public async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        DbContext? contexto = eventData.Context;
        if (Volatile.Read(ref _armada) == 1 && contexto is not null && ConfirmacaoDaBanca(contexto)
            && contexto.Database.GetDbConnection() is NpgsqlConnection conexao && Interlocked.Exchange(ref _armada, 0) == 1)
        {
            _retida.TrySetResult(conexao.ProcessID);
            await _liberada.Task.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);
        }
        return result;
    }

    private bool ConfirmacaoDaBanca(DbContext contexto) => contexto.ChangeTracker.Entries<DesignacaoNaBanca>()
        .Any(entrada => entrada.Entity.BancaId == _bancaId && entrada.Entity.PortariaId != null
            && entrada.State == EntityState.Modified);
}
