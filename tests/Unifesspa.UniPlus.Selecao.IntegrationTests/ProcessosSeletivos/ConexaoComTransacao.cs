namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

internal sealed class ConexaoComTransacao(NpgsqlConnection conexao, NpgsqlTransaction transacao) : IAsyncDisposable
{
    internal NpgsqlConnection Conexao { get; } = conexao;

    internal NpgsqlTransaction Transacao { get; } = transacao;

    internal async Task ConfirmarRecusadoAsync(string estado)
    {
        Func<Task> confirmar = async () => await Transacao.CommitAsync();
        (await confirmar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(estado);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await Transacao.DisposeAsync();
        }
        finally
        {
            await Conexao.DisposeAsync();
        }
    }
}
