namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ConflitosDoInep;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

public sealed class DecisaoDoConflitoDoInepConstraintViolationTests
{
    [Theory]
    [InlineData("23505", "ux_decisoes_do_conflito_do_inep_primeira", true)]
    [InlineData("23505", "ux_decisoes_do_conflito_do_inep_substitui", true)]
    [InlineData("23505", "outra", false)]
    [InlineData("23503", "ux_decisoes_do_conflito_do_inep_primeira", false)]
    public void EhConflito_ViolacaoDoBanco_ReconheceSomenteOsIndicesDaDecisao(string estado, string indice, bool esperado)
    {
        var interna = new PostgresException("erro", "ERROR", "ERROR", estado, constraintName: indice);
        var excecao = new DbUpdateException("erro", interna);
        DecisaoDoConflitoDoInepConstraintViolation.EhConflito(excecao).Should().Be(esperado);
    }
}
