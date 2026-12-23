namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Migrations.Operations;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public sealed class AdicionaNotasDaPropostaTests
{
    [Fact]
    public void Migration_SoCriaATabelaDasNotasEOIndiceDela()
    {
        IReadOnlyList<MigrationOperation> operacoes = new AdicionaNotasDaProposta().UpOperations;

        operacoes.Should().HaveCount(2);
        operacoes.OfType<CreateTableOperation>().Should().ContainSingle().Which.Name.Should().Be("notas_da_proposta");
        operacoes.OfType<CreateIndexOperation>().Should().ContainSingle().Which.Table.Should().Be("notas_da_proposta");
    }
}
