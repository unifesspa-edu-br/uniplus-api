namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Data.Common;
using System.Globalization;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

/// <summary>
/// Segura a confirmação da transação que registrou o ato do item armado, depois de ela ter travado o processo: é a publicação
/// real do item em andamento, com a trava que ela mantém até confirmar. Só a transação que enxerga o ato do ciclo do item, e que portanto
/// o gravou, é alvo; o controle age uma única vez.
/// </summary>
internal sealed class RetencaoDaConfirmacaoDaPublicacaoDoItem : DbTransactionInterceptor
{
    private const string AtoDoItem =
        "SELECT count(*) FROM selecao.atos_do_processo WHERE processo_seletivo_id = @processoId AND item_do_edital = @item AND ciclo_do_item = @ciclo";

    private static readonly TimeSpan LimiteDaEspera = TimeSpan.FromSeconds(60);

    private readonly TaskCompletionSource<int> _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Guid _processoId;
    private string _item = string.Empty;
    private int _ciclo;
    private int _armado;

    /// <summary>Arma o controle para a próxima confirmação que gravar o ato do ciclo do item (a chave da identidade dele) do processo.</summary>
    public void Armar(Guid processoId, string item, int ciclo = 1)
    {
        _processoId = processoId;
        _item = item;
        _ciclo = ciclo;
        Volatile.Write(ref _armado, 1);
    }

    /// <summary>Espera a confirmação ficar retida e devolve o processo do banco que atende a transação da publicação.</summary>
    public Task<int> AguardarRetidaAsync() => _retida.Task.WaitAsync(LimiteDaEspera);

    /// <summary>Solta a confirmação retida; sem retenção, não faz nada.</summary>
    public void Liberar() => _liberada.TrySetResult();

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if (Volatile.Read(ref _armado) == 1
            && transaction.Connection is NpgsqlConnection conexao
            && await GravouOAtoDoItemAsync(transaction, cancellationToken)
            && Interlocked.Exchange(ref _armado, 0) == 1)
        {
            _retida.TrySetResult(conexao.ProcessID);
            await _liberada.Task.WaitAsync(LimiteDaEspera, cancellationToken);
        }

        return result;
    }

    private async Task<bool> GravouOAtoDoItemAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = AtoDoItem;
        Parametro(comando, "processoId", _processoId);
        Parametro(comando, "item", _item);
        Parametro(comando, "ciclo", _ciclo);

        return Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }

    private static void Parametro(DbCommand comando, string nome, object valor)
    {
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = nome;
        parametro.Value = valor;
        comando.Parameters.Add(parametro);
    }
}
