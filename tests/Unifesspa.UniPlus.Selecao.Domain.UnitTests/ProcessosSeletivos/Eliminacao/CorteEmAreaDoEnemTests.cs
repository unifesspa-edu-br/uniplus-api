namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CorteEmAreaDoEnemTests
{
    [Fact]
    public void Corte_NotaAbaixoDoMinimo_Atinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 399.9m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Corte(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Corte_NotaIgualAoMinimo_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 400m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Corte(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void Corte_OutraArea_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Matematica, 0m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Corte(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void Corte_ProvaAusente_Atinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0m, SituacaoDaProvaNoEnem.Ausente));

        EliminacoesNasAreasDoEnem.Corte(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Corte_SemAreas_NaoAtinge()
    {
        var parametros = new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m);

        EliminacoesNasAreasDoEnem.Corte(parametros, AvaliacaoParaEliminacaoDeTeste.ComAreas()).Should().BeFalse();
    }

    [Fact]
    public void Corte_DuasAreasComMinimosDiferentes_AvaliaCadaArea()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(
            new AreaDaAvaliacao(AreaDoEnem.Redacao, 399m, SituacaoDaProvaNoEnem.Presente),
            new AreaDaAvaliacao(AreaDoEnem.Matematica, 500m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Corte(new(AreaDoEnem.Redacao, 400m), avaliacao).Should().BeTrue();
        EliminacoesNasAreasDoEnem.Corte(new(AreaDoEnem.Matematica, 500m), avaliacao).Should().BeFalse();
    }
}
