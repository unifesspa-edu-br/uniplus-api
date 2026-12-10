namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class AndamentoDaFaseCodigoTests
{
    [Theory]
    [InlineData(AndamentoDaFase.PorComecar, "POR_COMECAR")]
    [InlineData(AndamentoDaFase.EmAndamento, "EM_ANDAMENTO")]
    [InlineData(AndamentoDaFase.Concluida, "CONCLUIDA")]
    public void Codigo_ParaCadaAndamento_UsaOCodigoDeclarado(AndamentoDaFase andamento, string codigo)
    {
        andamento.Codigo().Should().Be(codigo);
        CatalogoDe<AndamentoDaFase>.Obter(codigo).Should().Be(andamento);
    }
}
