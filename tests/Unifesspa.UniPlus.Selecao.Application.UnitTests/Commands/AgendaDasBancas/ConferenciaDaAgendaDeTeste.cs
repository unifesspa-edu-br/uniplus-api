namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

internal static class ConferenciaDaAgendaDeTeste
{
    /// <summary>Confere todas as recusas, na ordem, e que nada foi gravado.</summary>
    internal static async Task ConferirSemGravarAsync(
        CenarioDaAgendaDeTeste cenario, Result<SessaoDaBancaGravadaDto> resultado, params (string? Campo, string Codigo)[] recusas)
    {
        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(recusas);
        await cenario.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}

/// <summary>O que o PostgreSQL devolve quando a gravação repete o valor de um índice único.</summary>
internal sealed class RepeticaoNoIndiceUnicoDeTeste(string indice) : Exception
{
    public string SqlState { get; } = "23505";
    public string ConstraintName { get; } = indice;
}
