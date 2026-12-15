namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Options;

using Npgsql;

public sealed record MetadadosDoPedidoDeEmail(SituacaoDoPedidoDeEmail Situacao, string Finalidade, int Tentativas, DateTimeOffset? ReservadoAte, DateTimeOffset CriadoEm)
{
    internal bool ReservaVencida(DateTimeOffset agora) => ReservadoAte is { } ate && ate < agora;
}

public interface IRepositorioDosPedidosDeEmail
{
    Task<int> MarcarReservasVencidasComoIncertoAsync(DateTimeOffset agora, CancellationToken ct);
    Task<int> ExpirarPendentesAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct);
    Task<int> LimparFalhosAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct);
    Task<int> LimparIncertoAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct);
    Task<int> ExcluirAceitosAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct);
    Task<MetadadosDoPedidoDeEmail?> LerMetadadosAsync(Guid id, CancellationToken ct);
    Task<int?> ReservarAsync(Guid id, string finalidade, TimeSpan prazoMaximoPendente, CancellationToken ct);
    Task<bool> MarcarFalhoSeVencidoAsync(Guid id, DateTimeOffset limite, CancellationToken ct);
    Task<byte[]?> LerConteudoAsync(Guid id, string finalidade, int tentativa, CancellationToken ct);
    Task<bool> RegistrarInicioDoEnvioAsync(Guid id, string finalidade, int tentativa, TimeSpan prazoMaximoPendente, CancellationToken ct);
    Task<bool> RegistrarAceiteAsync(Guid id, string finalidade, int tentativa, CancellationToken ct);
    Task<bool> LiberarReservaAsync(Guid id, string finalidade, int tentativa, CancellationToken ct);
    Task<bool> MarcarIncertoAsync(Guid id, string finalidade, int tentativa, CancellationToken ct);
    Task MarcarIncertoSeReservaVencidaAsync(Guid id, CancellationToken ct);
    Task<bool> MarcarFalhoAsync(Guid id, string finalidade, int tentativa, CancellationToken ct);
    Task<bool> MarcarFalhoPendenteAsync(Guid id, CancellationToken ct);
}

public sealed class RepositorioDosPedidosDeEmail(string conexao, IOptions<EmailSmtpOptions> opcoes, TimeProvider relogio) : IRepositorioDosPedidosDeEmail
{
    // O prazo ainda vale no instante do limite; o vencimento ocorre depois.
    private const string ReservaVencida = "reservado_ate < @agora";
    private const string PendenteComReservaVencida = "situacao = @pendente AND " + ReservaVencida;
    private const string PosseDoPedido = "id = @id AND finalidade = @finalidade AND tentativas = @tentativa AND situacao = @pendente";
    private const string PedidoExpirado = "criado_em < @limite";
    private const string ReservaValida = "NOT (" + ReservaVencida + ")";
    private const string PedidoValido = "NOT (" + PedidoExpirado + ")";
    private const string SetFalha = "situacao = @falho, falhou_em = @agora, reservado_ate = NULL";
    private const string SetIncerto = "situacao = @incerto, incerto_em = @agora, reservado_ate = NULL";
    private const string SetReservaVencida = SetIncerto + ", atualizado_em = @agora";
    private const string SetReservaSemEnvio = "situacao = @pendente, incerto_em = NULL, reservado_ate = NULL, atualizado_em = @agora";
    private const string AtualizarReservaVencida = "MERGE INTO plataforma.pedidos_de_email AS pedido USING (SELECT @agora AS instante) AS fonte ON ";
    private const string RamosDaReservaVencida = " WHEN MATCHED AND envio_iniciado_em IS NULL THEN UPDATE SET " + SetReservaSemEnvio + " WHEN MATCHED THEN UPDATE SET " + SetReservaVencida;
    internal const string SqlMarcarFalhoSeVencido = "UPDATE plataforma.pedidos_de_email SET " + SetFalha + ", atualizado_em = @agora WHERE id = @id AND situacao = @pendente AND envio_iniciado_em IS NULL AND " + PedidoExpirado;
    internal const string SqlMarcarIncertoSeReservaVencida = AtualizarReservaVencida + "(id = @id AND " + PendenteComReservaVencida + ")" + RamosDaReservaVencida;
    internal const string SqlMarcarReservasVencidasComoIncerto = AtualizarReservaVencida + "(" + PendenteComReservaVencida + ")" + RamosDaReservaVencida;
    internal const string SqlExpirarPendentes = "UPDATE plataforma.pedidos_de_email SET " + SetFalha + ", atualizado_em = @agora WHERE situacao = @pendente AND " + PedidoExpirado + " AND reservado_ate IS NULL";
    internal static readonly TimeSpan PrazoDeLeitura = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Folga = TimeSpan.FromMinutes(1);

    public async Task<MetadadosDoPedidoDeEmail?> LerMetadadosAsync(Guid id, CancellationToken ct)
    {
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, "SELECT situacao, finalidade, tentativas, reservado_ate, criado_em FROM plataforma.pedidos_de_email WHERE id = @id", id);
        using NpgsqlDataReader leitor = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await leitor.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        return new MetadadosDoPedidoDeEmail((SituacaoDoPedidoDeEmail)leitor.GetInt32(0), leitor.GetString(1), leitor.GetInt32(2),
            leitor.IsDBNull(3) ? null : leitor.GetFieldValue<DateTimeOffset>(3), leitor.GetFieldValue<DateTimeOffset>(4));
    }

    public async Task<int?> ReservarAsync(Guid id, string finalidade, TimeSpan prazoMaximoPendente, CancellationToken ct)
    {
        const string sql = "UPDATE plataforma.pedidos_de_email SET reservado_ate = @ate, tentativas = tentativas + 1, atualizado_em = @agora WHERE id = @id AND finalidade = @finalidade AND situacao = @pendente AND " + PedidoValido + " AND (reservado_ate IS NULL OR (" + ReservaVencida + " AND tentativas = 0)) RETURNING tentativas";
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, sql, id);
        cmd.Parameters.AddWithValue("finalidade", finalidade);
        DateTimeOffset agora = relogio.GetUtcNow();
        cmd.Parameters.AddWithValue("agora", agora);
        cmd.Parameters.AddWithValue("limite", LimitesDoPedidoDeEmail.LimiteDeExpiracaoDoPedido(agora, prazoMaximoPendente));
        cmd.Parameters.AddWithValue("ate", agora + opcoes.Value.TempoLimiteDeConexao + opcoes.Value.TempoLimiteDeEnvio + PrazoDeLeitura + Folga);
        return (int?)await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
    }

    public async Task<bool> MarcarFalhoSeVencidoAsync(Guid id, DateTimeOffset limite, CancellationToken ct)
    {
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, SqlMarcarFalhoSeVencido, id);
        cmd.Parameters.AddWithValue("agora", relogio.GetUtcNow());
        cmd.Parameters.AddWithValue("limite", limite);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }

    public async Task<byte[]?> LerConteudoAsync(Guid id, string finalidade, int tentativa, CancellationToken ct)
    {
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, "SELECT conteudo_cifrado FROM plataforma.pedidos_de_email WHERE " + PosseDoPedido + " AND " + ReservaValida, id);
        cmd.Parameters.AddWithValue("finalidade", finalidade);
        cmd.Parameters.AddWithValue("tentativa", tentativa);
        cmd.Parameters.AddWithValue("agora", relogio.GetUtcNow());
        return await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as byte[];
    }

    public async Task<bool> RegistrarInicioDoEnvioAsync(Guid id, string finalidade, int tentativa, TimeSpan prazoMaximoPendente, CancellationToken ct)
    {
        const string sql = "UPDATE plataforma.pedidos_de_email SET envio_iniciado_em = @agora, atualizado_em = @agora WHERE " + PosseDoPedido + " AND " + ReservaValida + " AND envio_iniciado_em IS NULL AND " + PedidoValido;
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, sql, id);
        cmd.Parameters.AddWithValue("finalidade", finalidade);
        DateTimeOffset agora = relogio.GetUtcNow();
        cmd.Parameters.AddWithValue("agora", agora);
        cmd.Parameters.AddWithValue("limite", LimitesDoPedidoDeEmail.LimiteDeExpiracaoDoPedido(agora, prazoMaximoPendente));
        cmd.Parameters.AddWithValue("tentativa", tentativa);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }

    public Task<bool> RegistrarAceiteAsync(Guid id, string finalidade, int tentativa, CancellationToken ct) => AtualizarAsync(id, finalidade, tentativa, "situacao = @aceito, aceito_em = @agora, conteudo_cifrado = NULL, reservado_ate = NULL", ct);
    public Task<bool> LiberarReservaAsync(Guid id, string finalidade, int tentativa, CancellationToken ct) => AtualizarAsync(id, finalidade, tentativa, "reservado_ate = NULL, envio_iniciado_em = NULL", ct);
    public Task<bool> MarcarIncertoAsync(Guid id, string finalidade, int tentativa, CancellationToken ct) => AtualizarAsync(id, finalidade, tentativa, SetIncerto, ct);
    public async Task MarcarIncertoSeReservaVencidaAsync(Guid id, CancellationToken ct)
    {
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, SqlMarcarIncertoSeReservaVencida, id);
        cmd.Parameters.AddWithValue("agora", relogio.GetUtcNow());
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
    public Task<bool> MarcarFalhoAsync(Guid id, string finalidade, int tentativa, CancellationToken ct) => AtualizarAsync(id, finalidade, tentativa, SetFalha, ct);

    public async Task<bool> MarcarFalhoPendenteAsync(Guid id, CancellationToken ct)
    {
        const string sql = "UPDATE plataforma.pedidos_de_email SET " + SetFalha + ", atualizado_em = @agora WHERE id = @id AND situacao = @pendente AND reservado_ate IS NULL AND envio_iniciado_em IS NULL";
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, sql, id);
        cmd.Parameters.AddWithValue("agora", relogio.GetUtcNow());
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }

    public Task<int> MarcarReservasVencidasComoIncertoAsync(DateTimeOffset agora, CancellationToken ct) =>
        LimparAsync(SqlMarcarReservasVencidasComoIncerto, agora, agora, ct);

    public Task<int> ExpirarPendentesAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct) =>
        LimparAsync(SqlExpirarPendentes, limite, agora, ct);

    public Task<int> LimparFalhosAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct) =>
        LimparAsync("UPDATE plataforma.pedidos_de_email SET conteudo_cifrado = NULL, atualizado_em = @agora WHERE situacao = @falho AND falhou_em < @limite AND conteudo_cifrado IS NOT NULL", limite, agora, ct);

    public Task<int> LimparIncertoAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct) =>
        LimparAsync("UPDATE plataforma.pedidos_de_email SET conteudo_cifrado = NULL, atualizado_em = @agora WHERE situacao = @incerto AND incerto_em < @limite AND conteudo_cifrado IS NOT NULL", limite, agora, ct);

    public Task<int> ExcluirAceitosAsync(DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct) =>
        LimparAsync("DELETE FROM plataforma.pedidos_de_email WHERE situacao = @aceito AND aceito_em < @limite", limite, agora, ct);

    private async Task<int> LimparAsync(string sql, DateTimeOffset limite, DateTimeOffset agora, CancellationToken ct)
    {
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = CriarComSituacoes(db, sql);
        cmd.Parameters.AddWithValue("limite", limite);
        cmd.Parameters.AddWithValue("agora", agora);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private async Task<bool> AtualizarAsync(Guid id, string finalidade, int tentativa, string alteracao, CancellationToken ct)
    {
        using NpgsqlConnection db = await AbrirAsync(ct).ConfigureAwait(false);
        using NpgsqlCommand cmd = Criar(db, $"UPDATE plataforma.pedidos_de_email SET {alteracao}, atualizado_em = @agora WHERE {PosseDoPedido}", id);
        cmd.Parameters.AddWithValue("finalidade", finalidade);
        cmd.Parameters.AddWithValue("agora", relogio.GetUtcNow());
        cmd.Parameters.AddWithValue("tentativa", tentativa);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }

    private async Task<NpgsqlConnection> AbrirAsync(CancellationToken ct)
    {
        NpgsqlConnection db = new(conexao);
        try { await db.OpenAsync(ct).ConfigureAwait(false); return db; }
        catch { await db.DisposeAsync().ConfigureAwait(false); throw; }
    }

    internal static NpgsqlCommand CriarComSituacoes(NpgsqlConnection db, string sql)
    {
        NpgsqlCommand cmd = new(sql, db);
        cmd.Parameters.AddWithValue("pendente", (int)SituacaoDoPedidoDeEmail.Pendente);
        cmd.Parameters.AddWithValue("aceito", (int)SituacaoDoPedidoDeEmail.Aceito);
        cmd.Parameters.AddWithValue("falho", (int)SituacaoDoPedidoDeEmail.Falho);
        cmd.Parameters.AddWithValue("incerto", (int)SituacaoDoPedidoDeEmail.AceiteIncerto);
        return cmd;
    }

    private static NpgsqlCommand Criar(NpgsqlConnection db, string sql, Guid id)
    {
        NpgsqlCommand cmd = CriarComSituacoes(db, sql);
        cmd.Parameters.AddWithValue("id", id);
        return cmd;
    }
}
