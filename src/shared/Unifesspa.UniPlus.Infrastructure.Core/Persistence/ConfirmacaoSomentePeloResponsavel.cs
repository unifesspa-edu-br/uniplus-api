namespace Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>Reserva a decisão sobre a transação compartilhada ao responsável pelo pedido.</summary>
public sealed class ConfirmacaoSomentePeloResponsavel : DbTransactionInterceptor
{
    public override InterceptionResult TransactionCommitting(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result) =>
        Suprimir(transaction, result);

    public override ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Suprimir(transaction, result));

    public override InterceptionResult TransactionRollingBack(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result) =>
        Suprimir(transaction, result);

    public override ValueTask<InterceptionResult> TransactionRollingBackAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Suprimir(transaction, result));

    private static InterceptionResult Suprimir(DbTransaction transaction, InterceptionResult result) =>
        ReferenceEquals(transaction, TransacaoDoPedidoComChave.Atual?.Transacao) ? InterceptionResult.Suppress() : result;
}
