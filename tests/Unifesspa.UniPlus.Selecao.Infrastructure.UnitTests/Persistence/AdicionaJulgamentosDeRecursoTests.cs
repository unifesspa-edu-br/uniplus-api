namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Migrations.Operations;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public sealed class AdicionaJulgamentosDeRecursoTests
{
    [Fact]
    public void Migration_SoCriaTabelasEIndicesNovos()
    {
        IReadOnlyList<MigrationOperation> operacoes = new AdicionaJulgamentosDeRecurso().UpOperations;
        string[] tabelas = [.. operacoes.OfType<CreateTableOperation>().Select(static operacao => operacao.Name)];

        tabelas.Should().HaveCount(8);
        operacoes.Should().OnlyContain(static operacao => operacao is CreateTableOperation || operacao is CreateIndexOperation);
        operacoes.OfType<CreateIndexOperation>().Select(static operacao => operacao.Table).Should().BeSubsetOf(tabelas);
    }
}
