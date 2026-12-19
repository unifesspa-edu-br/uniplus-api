namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

public sealed class FaltaEmDiaDeProvaDoEnemTests
{
    [Fact]
    public void Falta_AreaAusente_Atinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(
            new AreaDaAvaliacao(AreaDoEnem.Matematica, 0m, SituacaoDaProvaNoEnem.Ausente));

        EliminacoesNasAreasDoEnem.Falta(new(), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Falta_RedacaoAusente_Atinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(
            new AreaDaAvaliacao(AreaDoEnem.Redacao, 0m, SituacaoDaProvaNoEnem.Ausente));

        EliminacoesNasAreasDoEnem.Falta(new(), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Falta_SomenteAreasPresentes_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(
            new AreaDaAvaliacao(AreaDoEnem.Redacao, 0m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Falta(new(), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void Falta_RetornoSemResultado_AtingeSemInventarNotas()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.SemResultado();

        EliminacoesNasAreasDoEnem.Falta(new(), avaliacao).Should().BeTrue();
        EliminacoesNasAreasDoEnem.Zero(new(), avaliacao).Should().BeFalse();
        EliminacoesNasAreasDoEnem.Corte(new(AreaDoEnem.Redacao, 400m), avaliacao).Should().BeFalse();
    }
}
