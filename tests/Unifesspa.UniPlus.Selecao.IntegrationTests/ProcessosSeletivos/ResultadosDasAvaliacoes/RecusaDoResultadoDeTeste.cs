namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using AwesomeAssertions;

using Npgsql;

/// <summary>Confere qual restrição do banco recusou uma gravação.</summary>
internal static class RecusaDoResultadoDeTeste
{
    // A recusa dentro do comando chega no invólucro do EF; a conferência adiada recusa ao confirmar a transação e chega sem ele.
    internal static async Task ConferirRecusaAsync(Func<Task> gravacao, string restricao)
    {
        Exception recusa = (await gravacao.Should().ThrowAsync<Exception>()).Which;

        (recusa as PostgresException ?? recusa.InnerException).Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(restricao);
    }
}
