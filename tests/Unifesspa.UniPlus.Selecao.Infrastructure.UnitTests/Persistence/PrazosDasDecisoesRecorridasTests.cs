namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class PrazosDasDecisoesRecorridasTests
{
    [Fact(DisplayName = "Sem decisão recorrida, a resposta é vazia e o banco não é consultado")]
    public async Task ListaVazia_NaoConsultaOBanco()
    {
        using UniPlusDbContext contexto = ModeloDaSelecao.ContextoSemBanco();

        (await new PrazoDeRecursoRepository(contexto).ObterPrazosDasDecisoesAsync([])).Should().BeEmpty();
    }
}
