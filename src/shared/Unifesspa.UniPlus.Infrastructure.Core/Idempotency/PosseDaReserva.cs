namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using Wolverine.Runtime;

internal sealed class PosseDaReserva(IDbContextTransaction transacao, TransacaoDoPedidoComChave pedido) : IAsyncDisposable
{
    private bool _encerrada;
    public TransacaoDoPedidoComChave Pedido { get; } = pedido;

    public static async Task<PosseDaReserva> AbrirAsync(IServiceProvider servicos, CancellationToken cancellationToken)
    {
        UniPlusDbContext contexto = servicos.GetRequiredService<UniPlusDbContext>();
        IWolverineRuntime runtime = servicos.GetRequiredService<IWolverineRuntime>();
        IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        TransacaoDoPedidoComChave pedido = new(contexto.Database.GetDbConnection(), transacao.GetDbTransaction(), runtime);
        return new PosseDaReserva(transacao, pedido);
    }

    public async Task DesfazerAsync()
    {
        if (_encerrada) return;
        await Pedido.DesfazerAsync(CancellationToken.None).ConfigureAwait(false);
        await DisposeAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_encerrada) return;
        _encerrada = true;
        await transacao.DisposeAsync().ConfigureAwait(false);
    }
}
