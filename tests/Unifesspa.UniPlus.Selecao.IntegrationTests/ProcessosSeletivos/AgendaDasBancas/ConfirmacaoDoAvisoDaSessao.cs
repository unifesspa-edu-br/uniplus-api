namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Events;

/// <summary>Observa a participação e o envelope pela conexão que está prestes a confirmar a marcação.</summary>
internal sealed class ConfirmacaoDoAvisoDaSessao : DbTransactionInterceptor
{
    private const string ParticipacaoEOutbox = """
        SELECT p.id, EXISTS (
            SELECT 1 FROM wolverine.wolverine_outgoing_envelopes e
            WHERE e.message_type = @tipo AND position(convert_to(p.id::text, 'UTF8') in e.body) > 0)
        FROM selecao.participantes_da_sessao p
        JOIN selecao.sessoes_da_banca s ON s.id = p.sessao_id
        WHERE s.banca_id = @banca
        """;

    private Guid _banca;
    private bool _falhar;
    private int _armado;

    internal (Guid Participacao, bool AvisoNoOutbox) Conteudo { get; private set; }

    internal void Armar(Guid banca, bool falhar)
    {
        _banca = banca;
        _falhar = falhar;
        Conteudo = default;
        Volatile.Write(ref _armado, 1);
    }

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (Volatile.Read(ref _armado) == 1 && await LerAsync(transaction, cancellationToken) is { } observado
            && Interlocked.Exchange(ref _armado, 0) == 1)
        {
            Conteudo = observado;
            if (_falhar) throw new InvalidOperationException("Falha antes da confirmação da sessão (simulada).");
        }

        return result;
    }

    private async Task<(Guid, bool)?> LerAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using NpgsqlCommand comando = new(ParticipacaoEOutbox, (NpgsqlConnection)transaction.Connection!, (NpgsqlTransaction)transaction);
        comando.Parameters.AddWithValue("banca", _banca);
        comando.Parameters.AddWithValue("tipo", typeof(SessaoDoParticipanteDefinidaEvent).FullName!);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(cancellationToken);
        return await leitor.ReadAsync(cancellationToken) ? (leitor.GetGuid(0), leitor.GetBoolean(1)) : null;
    }
}
