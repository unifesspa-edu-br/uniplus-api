namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Data.Common;
using System.Globalization;

using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class FalhaNoCommitDaConversao : DbTransactionInterceptor
{
    private int _restantes;
    private int _disparos;
    private int _pedidos;
    private Guid _pedido;

    internal int Disparos => Volatile.Read(ref _disparos);
    internal int PedidosNaTransacaoDaUltimaFalha => Volatile.Read(ref _pedidos);
    internal void Armar(int vezes, Guid pedido)
    {
        _pedido = pedido;
        Volatile.Write(ref _disparos, 0);
        Volatile.Write(ref _restantes, vezes);
    }

    internal void Desarmar() => Volatile.Write(ref _restantes, 0);

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _restantes) <= 0) return result;
        Interlocked.Decrement(ref _restantes);
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = "SELECT count(*) FROM plataforma.pedidos_de_email WHERE id = @id";
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "id";
        parametro.Value = _pedido;
        comando.Parameters.Add(parametro);
        Volatile.Write(ref _pedidos, Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture));
        Interlocked.Increment(ref _disparos);
        throw new InvalidOperationException("Falha no commit (simulada).");
    }
}
