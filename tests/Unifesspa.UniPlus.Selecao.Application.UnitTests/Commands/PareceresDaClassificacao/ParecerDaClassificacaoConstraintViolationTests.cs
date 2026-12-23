namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PareceresDaClassificacao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;

public sealed class ParecerDaClassificacaoConstraintViolationTests
{
    [Theory(DisplayName = "Só a violação de um dos índices únicos do histórico do parecer é conflito")]
    [InlineData("23505", "ux_pareceres_da_classificacao_primeiro", true)]
    [InlineData("23505", "ux_pareceres_da_classificacao_substitui", true)]
    [InlineData("23505", "outra", false)]
    [InlineData("23503", "ux_pareceres_da_classificacao_primeiro", false)]
    public void EhConflito_ViolacaoDoBanco_ReconheceSomenteOsIndicesDoParecer(string estado, string indice, bool esperado)
    {
        PostgresException interna = new("erro", "ERROR", "ERROR", estado, constraintName: indice);

        ParecerDaClassificacaoConstraintViolation.EhConflito(new DbUpdateException("erro", interna)).Should().Be(esperado);
    }
}
