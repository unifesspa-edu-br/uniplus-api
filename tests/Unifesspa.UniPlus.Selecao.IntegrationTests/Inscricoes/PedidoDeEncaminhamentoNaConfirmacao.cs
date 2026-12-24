namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Collections.Concurrent;
using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
/// Lê, dentro de cada transação prestes a ser confirmada, as mensagens que citam a convocação e, se pedido, impede a confirmação da que
/// tem alguma.
/// </summary>
internal sealed class PedidoDeEncaminhamentoNaConfirmacao(Guid convocacaoId, bool impedir = false) : DbTransactionInterceptor
{
    private const string Mensagens = """
        SELECT id FROM wolverine.wolverine_outgoing_envelopes WHERE position(convert_to(@convocacao, 'UTF8') in body) > 0
        UNION SELECT id FROM wolverine.wolverine_incoming_envelopes WHERE position(convert_to(@convocacao, 'UTF8') in body) > 0
        """;

    private readonly ConcurrentDictionary<Guid, bool> _vistas = new();

    /// <summary>As mensagens diferentes que alguma transação gravou para a convocação.</summary>
    internal int MensagensVistas => _vistas.Count;

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        List<Guid> daTransacao = await LerAsync(transaction, cancellationToken);
        daTransacao.ForEach(id => _vistas.TryAdd(id, true));
        return impedir && daTransacao.Count > 0
            ? throw new InvalidOperationException("Falha antes da confirmação do envio (simulada).")
            : result;
    }

    private async Task<List<Guid>> LerAsync(DbTransaction transacao, CancellationToken cancellationToken)
    {
        await using DbCommand comando = transacao.Connection!.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = Mensagens;
        DbParameter parametro = comando.CreateParameter();
        (parametro.ParameterName, parametro.Value) = ("convocacao", convocacaoId.ToString("D"));
        comando.Parameters.Add(parametro);
        await using DbDataReader leitor = await comando.ExecuteReaderAsync(cancellationToken);
        List<Guid> ids = [];
        while (await leitor.ReadAsync(cancellationToken)) ids.Add(leitor.GetGuid(0));
        return ids;
    }
}
