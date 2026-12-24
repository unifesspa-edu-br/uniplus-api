namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Data.Common;
using System.Globalization;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

/// <summary>
/// Segura a confirmação da transação que gravou a importação de notas do processo armado: é a importação real em andamento, com a
/// trava do processo que ela mantém até confirmar. O controle age uma única vez.
/// </summary>
internal sealed class RetencaoDaConfirmacaoDaImportacaoDeNotas : DbTransactionInterceptor
{
    private const string Importacoes = "SELECT count(*) FROM selecao.importacoes_de_notas_do_enem WHERE processo_seletivo_id = @processoId";

    private static readonly TimeSpan LimiteDaEspera = TimeSpan.FromSeconds(60);

    private readonly TaskCompletionSource<int> _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Guid _processoId;
    private int _armado;

    public void Armar(Guid processoId)
    {
        _processoId = processoId;
        Volatile.Write(ref _armado, 1);
    }

    /// <summary>Espera a confirmação ficar retida e devolve o processo do banco que atende a transação da importação.</summary>
    public Task<int> AguardarRetidaAsync() => _retida.Task.WaitAsync(LimiteDaEspera);

    public void Liberar() => _liberada.TrySetResult();

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if (Volatile.Read(ref _armado) == 1
            && transaction.Connection is NpgsqlConnection conexao
            && await GravouAImportacaoAsync(transaction, cancellationToken)
            && Interlocked.Exchange(ref _armado, 0) == 1)
        {
            _retida.TrySetResult(conexao.ProcessID);
            await _liberada.Task.WaitAsync(LimiteDaEspera, cancellationToken);
        }

        return result;
    }

    private async Task<bool> GravouAImportacaoAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = Importacoes;
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "processoId";
        parametro.Value = _processoId;
        comando.Parameters.Add(parametro);

        return Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }
}
