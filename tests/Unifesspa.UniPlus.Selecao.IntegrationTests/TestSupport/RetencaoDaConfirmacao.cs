namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using System.Data.Common;
using System.Globalization;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

/// <summary>
/// Segura a confirmação da primeira transação que gravou o que <paramref name="consulta"/> conta: é a operação real em andamento, com a
/// trava que ela mantém até confirmar. O controle age uma única vez.
/// </summary>
/// <param name="consulta">Conta, dentro da transação, o que ela gravou; zero quer dizer que não é a transação esperada.</param>
internal sealed class RetencaoDaConfirmacao(string consulta) : DbTransactionInterceptor
{
    private static readonly TimeSpan LimiteDaEspera = TimeSpan.FromSeconds(60);

    private readonly TaskCompletionSource<int> _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private (string Nome, object Valor)[] _parametros = [];
    private int _armado;

    /// <summary>A importação de notas do processo armado.</summary>
    internal static RetencaoDaConfirmacao DaImportacaoDeNotas() =>
        new("SELECT count(*) FROM selecao.importacoes_de_notas_do_enem WHERE processo_seletivo_id = @processoId");

    /// <summary>A primeira confirmação do fim da importação das notas do processo armado, que ainda não pode ter nenhuma gravada.</summary>
    internal static RetencaoDaConfirmacao DaConfirmacaoDasNotas() =>
        new("SELECT count(*) FROM selecao.confirmacoes_das_notas_do_enem WHERE processo_seletivo_id = @processoId");

    /// <summary>A primeira decisão de um conflito do INEP do processo armado, que ainda não pode ter nenhuma gravada.</summary>
    internal static RetencaoDaConfirmacao DaDecisaoDoConflito() => new("""
        SELECT count(*) FROM selecao.decisoes_do_conflito_do_inep AS decisao
        JOIN selecao.ocorrencias_da_importacao AS ocorrencia ON ocorrencia.id = decisao.ocorrencia_id
        JOIN selecao.importacoes_de_notas_do_enem AS importacao ON importacao.id = ocorrencia.importacao_id
        WHERE importacao.processo_seletivo_id = @processoId
        """);

    /// <summary>A inscrição do processo armado: só conta a linha gravada por esta transação ou por outra ainda sem confirmar.</summary>
    internal static RetencaoDaConfirmacao DaInscricao() => new(
        "SELECT count(*) FROM selecao.inscricoes WHERE processo_seletivo_id = @processoId AND xmin::text::bigint >= txid_snapshot_xmin(txid_current_snapshot())");

    /// <summary>A publicação do ato do ciclo do item armado: só a transação que o gravou o enxerga antes de confirmar.</summary>
    internal static RetencaoDaConfirmacao DaPublicacaoDoItem() => new(
        "SELECT count(*) FROM selecao.atos_do_processo WHERE processo_seletivo_id = @processoId AND item_do_edital = @item AND ciclo_do_item = @ciclo");

    /// <summary>O parecer da classificação do processo armado, quando ainda não há outro gravado nele.</summary>
    internal static RetencaoDaConfirmacao DoParecer() =>
        new("SELECT count(*) FROM selecao.pareceres_da_classificacao WHERE processo_seletivo_id = @processoId");

    /// <summary>Arma o controle para a próxima confirmação que gravar algo do processo.</summary>
    public void Armar(Guid processoId) => Armar([("processoId", processoId)]);

    /// <summary>Arma o controle para a próxima confirmação que gravar o ato do ciclo do item (a chave da identidade dele) do processo.</summary>
    public void Armar(Guid processoId, string item, int ciclo = 1) => Armar([("processoId", processoId), ("item", item), ("ciclo", ciclo)]);

    /// <summary>Espera a confirmação ficar retida e devolve o processo do banco que atende a transação.</summary>
    public Task<int> AguardarRetidaAsync() => _retida.Task.WaitAsync(LimiteDaEspera);

    /// <summary>Solta a confirmação retida; sem retenção, não faz nada.</summary>
    public void Liberar() => _liberada.TrySetResult();

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if (Volatile.Read(ref _armado) == 1
            && transaction.Connection is NpgsqlConnection conexao
            && await GravouAsync(transaction, cancellationToken)
            && Interlocked.Exchange(ref _armado, 0) == 1)
        {
            _retida.TrySetResult(conexao.ProcessID);
            await _liberada.Task.WaitAsync(LimiteDaEspera, cancellationToken);
        }

        return result;
    }

    private void Armar((string Nome, object Valor)[] parametros)
    {
        _parametros = parametros;
        Volatile.Write(ref _armado, 1);
    }

    private async Task<bool> GravouAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = consulta;
        foreach ((string nome, object valor) in _parametros)
        {
            DbParameter parametro = comando.CreateParameter();
            parametro.ParameterName = nome;
            parametro.Value = valor;
            comando.Parameters.Add(parametro);
        }

        return Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }
}
