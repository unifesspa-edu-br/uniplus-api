namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ComposicaoDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

public sealed class ConstraintVioladaNaGravacaoTests
{
    [Theory]
    [InlineData("23P01", "restricao")]
    [InlineData("23505", "restricao")]
    [InlineData("23514", "restricao")]
    [InlineData("23503", null)]
    public void NomeDaConstraintViolada_EstadoDoBanco_DevolveNomeQuandoReconhecido(string estado, string? esperado)
    {
        var interna = new PostgresException("erro", "ERROR", "ERROR", estado, constraintName: "restricao");
        var excecao = new DbUpdateException("erro", interna);
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao).Should().Be(esperado);
    }
}
