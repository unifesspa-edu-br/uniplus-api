namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Data.Common;
using System.Globalization;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

/// <summary>
/// Segura a confirmação da transação que gravou a inscrição do processo armado, depois de ela ter travado o processo para
/// leitura: é a inscrição real em andamento, com a trava que o envio mantém até confirmar. Só a transação que gravou, ou que deixou por confirmar, uma linha
/// de inscrição do processo é alvo, e o controle age uma única vez.
/// </summary>
internal sealed class RetencaoDaConfirmacaoDaInscricao : DbTransactionInterceptor
{
    private const string LinhasDeInscricaoDestaTransacao =
        "SELECT count(*) FROM selecao.inscricoes WHERE processo_seletivo_id = @processoId AND xmin::text::bigint >= txid_snapshot_xmin(txid_current_snapshot())";

    private static readonly TimeSpan LimiteDaEspera = TimeSpan.FromSeconds(60);

    private readonly TaskCompletionSource<int> _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Guid _processoId;
    private int _armado;

    /// <summary>Arma o controle para a próxima confirmação de uma inscrição do processo.</summary>
    public void Armar(Guid processoId)
    {
        _processoId = processoId;
        Volatile.Write(ref _armado, 1);
    }

    /// <summary>Espera a confirmação ficar retida e devolve o processo do banco que atende a transação da inscrição.</summary>
    public Task<int> AguardarRetidaAsync() => _retida.Task.WaitAsync(LimiteDaEspera);

    /// <summary>Solta a confirmação retida; sem retenção, não faz nada.</summary>
    public void Liberar() => _liberada.TrySetResult();

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if (Volatile.Read(ref _armado) == 1
            && transaction.Connection is NpgsqlConnection conexao
            && await GravouInscricaoDoProcessoAsync(transaction, cancellationToken)
            && Interlocked.Exchange(ref _armado, 0) == 1)
        {
            _retida.TrySetResult(conexao.ProcessID);
            await _liberada.Task.WaitAsync(LimiteDaEspera, cancellationToken);
        }

        return result;
    }

    private async Task<bool> GravouInscricaoDoProcessoAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = LinhasDeInscricaoDestaTransacao;
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "processoId";
        parametro.Value = _processoId;
        comando.Parameters.Add(parametro);

        return Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }
}
