namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ZeroEmAreaDoEnemTests
{
    [Fact]
    public void Zero_NotaZeroComPresenca_Atinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Matematica, 0m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Zero(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Zero_NotaZeroComAusencia_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Matematica, 0m, SituacaoDaProvaNoEnem.Ausente));

        EliminacoesNasAreasDoEnem.Zero(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void Zero_RedacaoComZeroEPresenca_Atinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Zero(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Zero_NotaPositiva_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0.1m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Zero(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void Zero_AreaForaDoEnemComZeroEPresenca_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao("AREA_QUE_NAO_EXISTE", 0m, SituacaoDaProvaNoEnem.Presente));

        EliminacoesNasAreasDoEnem.Zero(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), avaliacao).Should().BeFalse();
    }
}
