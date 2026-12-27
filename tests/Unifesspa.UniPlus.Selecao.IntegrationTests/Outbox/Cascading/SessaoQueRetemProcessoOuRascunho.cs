namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;

using Npgsql;

/// <summary>
/// Uma sessão do teste que trava a linha de um processo ou rascunho e a mantém, em conexão própria, para que a operação real que
/// chegar depois espere por ela. O que a operação que espera já segurou é lido do catálogo do banco por outra conexão,
/// sem gancho no código de produção.
/// </summary>
internal sealed class SessaoQueRetemProcessoOuRascunho : IRetencaoDoProcesso, IAsyncDisposable
{
    private const string TravaDoProcesso = "SELECT 1 FROM selecao.processos_seletivos WHERE id = @processo FOR UPDATE";

    // A primeira operação espera pela transação que retém a linha; as seguintes esperam pelo bloqueio da linha que a primeira
    // segura na fila, e o banco as aponta como bloqueadas por ela, não pela sessão que retém. A fila é a cadeia inteira.
    private const string SessoesNaFilaDesteBloqueio = """
        WITH RECURSIVE na_fila(pid) AS (
            SELECT pid FROM pg_stat_activity WHERE datname = current_database() AND @retida = ANY(pg_blocking_pids(pid))
            UNION
            SELECT a.pid FROM pg_stat_activity a JOIN na_fila f ON f.pid = ANY(pg_blocking_pids(a.pid)) WHERE a.datname = current_database()
        )
        SELECT pid::text FROM na_fila
        """;

    // Leitura pega só AccessShareLock; qualquer outro modo numa tabela de Publicações ou da divulgação é escrita ou trava de linha.
    private const string TravasDeEscritaDasSessoesEmEspera = """
        SELECT n.nspname || '.' || c.relname || ' ' || l.mode
        FROM pg_locks l
        JOIN pg_class c ON c.oid = l.relation
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE l.locktype = 'relation' AND l.mode <> 'AccessShareLock'
          AND l.pid IN (SELECT pid FROM pg_stat_activity WHERE datname = current_database() AND @retida = ANY(pg_blocking_pids(pid)))
          AND (n.nspname = 'publicacoes' OR (n.nspname = 'selecao' AND c.relname LIKE 'certames\_divulgados%'))
        ORDER BY 1
        """;

    private readonly string _connectionString;
    private readonly NpgsqlConnection _conexao;
    private readonly NpgsqlTransaction _transacao;
    private readonly int _pid;
    private bool _liberada;

    private SessaoQueRetemProcessoOuRascunho(string connectionString, NpgsqlConnection conexao, NpgsqlTransaction transacao, int pid)
    {
        _connectionString = connectionString;
        _conexao = conexao;
        _transacao = transacao;
        _pid = pid;
    }

    public static async Task<SessaoQueRetemProcessoOuRascunho> AbrirAsync(string connectionString, Guid processoId)
    {
        return await AbrirAsync(connectionString, processoId, TravaDoProcesso);
    }

    /// <summary>A trava compartilhada do processo, a primeira que o cálculo da classificação toma e mantém até terminar.</summary>
    public static Task<SessaoQueRetemProcessoOuRascunho> AbrirCompartilhadaAsync(string connectionString, Guid processoId) =>
        AbrirAsync(connectionString, processoId, "SELECT 1 FROM selecao.processos_seletivos WHERE id = @processo FOR SHARE");

    public static Task<SessaoQueRetemProcessoOuRascunho> AbrirRascunhoAsync(string connectionString, Guid id) =>
        AbrirAsync(connectionString, id, "SELECT 1 FROM selecao.rascunhos_processos_seletivos WHERE id = @processo FOR UPDATE");

    private static async Task<SessaoQueRetemProcessoOuRascunho> AbrirAsync(string connectionString, Guid processoId, string sql)
    {
        NpgsqlConnection conexao = new(connectionString);
        await conexao.OpenAsync();
        NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using (NpgsqlCommand trava = new(sql, conexao, transacao))
        {
            trava.Parameters.AddWithValue("processo", processoId);
            await trava.ExecuteNonQueryAsync();
        }

        return new SessaoQueRetemProcessoOuRascunho(connectionString, conexao, transacao, conexao.ProcessID);
    }

    /// <summary>Espera o banco registrar uma sessão esperando por esta trava: a operação chegou ao ponto da disputa.</summary>
    public Task AguardarOperacaoEsperandoAsync() => AguardarOperacoesEsperandoAsync(1);

    /// <summary>Espera o banco registrar a quantidade de sessões na fila deste bloqueio: as operações chegaram, em ordem, ao ponto da disputa.</summary>
    public async Task AguardarOperacoesEsperandoAsync(int quantidade)
    {
        DateTimeOffset limite = DateTimeOffset.UtcNow.AddSeconds(30);
        while ((await ListarAsync(SessoesNaFilaDesteBloqueio)).Count < quantidade)
        {
            if (DateTimeOffset.UtcNow > limite)
            {
                throw new TimeoutException($"Menos de {quantidade.ToString(CultureInfo.InvariantCulture)} sessões ficaram na fila do bloqueio do processo mantida pela sessão {_pid.ToString(CultureInfo.InvariantCulture)}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }

    /// <summary>As tabelas de Publicações e da divulgação em que as sessões que esperam por esta trava seguram escrita ou trava de linha.</summary>
    public Task<IReadOnlyList<string>> TravasDeEscritaDaOperacaoEmEsperaAsync() => ListarAsync(TravasDeEscritaDasSessoesEmEspera);

    /// <summary>Solta a linha retida; chamar de novo não faz nada, para que a liberação também caiba no encerramento.</summary>
    public async Task LiberarAsync()
    {
        if (_liberada)
        {
            return;
        }

        _liberada = true;
        await _transacao.RollbackAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _transacao.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private async Task<IReadOnlyList<string>> ListarAsync(string consulta)
    {
        await using NpgsqlConnection observadora = new(_connectionString);
        await observadora.OpenAsync();
        await using NpgsqlCommand comando = new(consulta, observadora);
        comando.Parameters.AddWithValue("retida", _pid);
        List<string> linhas = [];
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        while (await leitor.ReadAsync())
        {
            linhas.Add(leitor.GetString(0));
        }

        return linhas;
    }
}
