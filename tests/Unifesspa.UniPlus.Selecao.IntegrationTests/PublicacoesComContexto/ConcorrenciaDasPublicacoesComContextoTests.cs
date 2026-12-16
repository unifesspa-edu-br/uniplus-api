namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

public sealed class ConcorrenciaDasPublicacoesComContextoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Fact]
    public Task ConsolidadoConcorrente_PrimeiraConfirmada_SegundaViolaUnicidade() => ConferirDisputaAsync(false, true);

    [Fact]
    public Task MesmaBancaConcorrente_PrimeiraConfirmada_SegundaViolaUnicidade() => ConferirDisputaAsync(true, true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MesmaOcorrencia_PrimeiraDesfeita_SegundaConfirma(bool porBanca) => ConferirDisputaAsync(porBanca, false);

    private async Task ConferirDisputaAsync(bool porBanca, bool confirmarPrimeira)
    {
        await using NpgsqlConnection primeira = await banco.AbrirAsync();
        await using NpgsqlConnection segunda = await banco.AbrirAsync();
        await using NpgsqlConnection observadora = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(primeira);
        Guid atoPrimeiro = Guid.NewGuid();
        Guid atoSegundo = Guid.NewGuid();
        Guid? banca = porBanca ? cenario.Banca : null;
        await using NpgsqlTransaction transacao = await primeira.BeginTransactionAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(primeira, cenario.InserirAto(atoPrimeiro) + cenario.InserirPublicacao(atoPrimeiro, banca));
        Task<PostgresException?> tentativa = GravarSegundaAsync(segunda, cenario, atoSegundo, banca);
        await ConcluirDisputaAsync(observadora, transacao, tentativa, cenario,
            new(primeira.ProcessID, segunda.ProcessID, atoPrimeiro, atoSegundo, confirmarPrimeira));
    }

    private static async Task ConcluirDisputaAsync(NpgsqlConnection observadora, NpgsqlTransaction transacao,
        Task<PostgresException?> tentativa, CenarioDasPublicacoesComContexto cenario, Disputa disputa)
    {
        try
        {
            await EsperarBloqueioAsync(observadora, disputa.Primeira, disputa.Segunda);
            await ConcluirTransacaoAsync(transacao, disputa.ConfirmarPrimeira);
            await ConferirResultadoAsync(observadora, cenario, await tentativa, disputa.ConfirmarPrimeira, disputa.AtoPrimeiro, disputa.AtoSegundo);
        }
        finally
        {
            if (!tentativa.IsCompleted)
            {
                await transacao.RollbackAsync();
                await tentativa;
            }
        }
    }

    private static async Task ConcluirTransacaoAsync(NpgsqlTransaction transacao, bool confirmar)
    {
        if (confirmar)
        {
            await transacao.CommitAsync();
        }
        else
        {
            await transacao.RollbackAsync();
        }
    }

    private static async Task ConferirResultadoAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario,
        PostgresException? erro, bool confirmarPrimeira, Guid atoPrimeiro, Guid atoSegundo)
    {
        if (confirmarPrimeira)
        {
            erro.Should().NotBeNull();
            erro!.SqlState.Should().Be("23505");
            erro.ConstraintName.Should().Be("ux_publicacoes_com_contexto_ocorrencia");
        }
        else
        {
            erro.Should().BeNull();
        }
        (await cenario.ContarAsync(conexao, "atos_do_processo")).Should().Be(1);
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(1);
        await ConferirAtoVencedorAsync(conexao, confirmarPrimeira ? atoPrimeiro : atoSegundo);
    }

    private static async Task<PostgresException?> GravarSegundaAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, Guid ato, Guid? banca)
    {
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        try
        {
            await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(ato) + cenario.InserirPublicacao(ato, banca));
            await transacao.CommitAsync();
            return null;
        }
        catch (PostgresException erro) { await transacao.RollbackAsync(); return erro; }
    }

    private static async Task EsperarBloqueioAsync(NpgsqlConnection conexao, int primeira, int segunda)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(20));
        await using NpgsqlCommand comando = new("SELECT wait_event_type = 'Lock' AND @primeira = ANY(pg_blocking_pids(pid)) FROM pg_stat_activity WHERE pid = @segunda", conexao);
        comando.Parameters.AddWithValue("primeira", primeira);
        comando.Parameters.AddWithValue("segunda", segunda);
        if (await SessaoBloqueadaAsync(comando, prazo.Token))
        {
            return;
        }
        throw new TimeoutException("A segunda sessão não apareceu bloqueada pela primeira.");
    }

    private static async Task<bool> SessaoBloqueadaAsync(NpgsqlCommand comando, CancellationToken prazo)
    {
        try
        {
            while (await comando.ExecuteScalarAsync(prazo) is not true)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), prazo);
            }
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private sealed record Disputa(int Primeira, int Segunda, Guid AtoPrimeiro, Guid AtoSegundo, bool ConfirmarPrimeira);

    private static async Task ConferirAtoVencedorAsync(NpgsqlConnection conexao, Guid ato)
    {
        await using NpgsqlCommand comando = new("SELECT count(*) FROM selecao.publicacoes_com_contexto WHERE ato_id = @ato", conexao);
        comando.Parameters.AddWithValue("ato", ato);
        ((long)(await comando.ExecuteScalarAsync())!).Should().Be(1);
    }
}
