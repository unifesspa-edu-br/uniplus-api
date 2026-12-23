namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using System.Globalization;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>Confere, no catálogo do banco, que alguma sessão está parada esperando o bloqueio de uma linha.</summary>
internal static class SessaoEsperandoBloqueio
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(10);

    /// <summary>Espera até que uma sessão esteja esperando o bloqueio da linha pedida por <paramref name="trechoDoComando"/>.</summary>
    public static async Task AguardarAsync(ProcessoSeletivoDbFixture fixture, string trechoDoComando)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await EsperaPorCondicao.AguardarAsync(_ => HaSessaoEsperandoAsync(conexao, trechoDoComando), Limite,
            () => Task.FromResult($"Nenhuma sessão esperou o bloqueio de '{trechoDoComando}' dentro de {Limite}."));
    }

    /// <summary>Espera até que alguma sessão esteja parada pela transação de <paramref name="pidBloqueador"/>.</summary>
    public static async Task AguardarPorQuemRetemAsync(string conexaoDoBanco, int pidBloqueador)
    {
        await using NpgsqlConnection conexao = new(conexaoDoBanco);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = CriarComando(conexao, "@pidBloqueador = ANY(pg_blocking_pids(pid))");
        comando.Parameters.AddWithValue("pidBloqueador", pidBloqueador);
        await EsperaPorCondicao.AguardarAsync(async token => await comando.ExecuteScalarAsync(token) is true, Limite,
            () => Task.FromResult($"Nenhuma sessão esperou pela sessão {pidBloqueador.ToString(CultureInfo.InvariantCulture)} dentro de {Limite}."));
    }

    public static async Task AguardarAsync(string conexaoDoBanco, int identificador, int intervaloEmMilissegundos, int? pidBloqueador = null)
    {
        await using NpgsqlConnection conexao = new(conexaoDoBanco);
        await conexao.OpenAsync();
        string filtro = pidBloqueador.HasValue
            ? "pid = @identificador AND @pidBloqueador = ANY(pg_blocking_pids(pid))"
            : "pid = @identificador";
        await using NpgsqlCommand comando = CriarComando(conexao, filtro);
        comando.Parameters.AddWithValue("identificador", identificador);
        if (pidBloqueador.HasValue)
        {
            comando.Parameters.AddWithValue("pidBloqueador", pidBloqueador.Value);
        }
        using CancellationTokenSource prazo = new(Limite);
        await EsperaPorCondicao.AguardarAsync(async token => await comando.ExecuteScalarAsync(token) is true, prazo.Token, intervaloEmMilissegundos);
    }

    private static async Task<bool> HaSessaoEsperandoAsync(NpgsqlConnection conexao, string trechoDoComando)
    {
        await using NpgsqlCommand comando = CriarComando(conexao, "query LIKE '%' || @trecho || '%'");
        comando.Parameters.AddWithValue("trecho", trechoDoComando);
        return await comando.ExecuteScalarAsync() is true;
    }
    private static NpgsqlCommand CriarComando(NpgsqlConnection conexao, string filtro) =>
        new($"SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND {filtro})", conexao);

}
