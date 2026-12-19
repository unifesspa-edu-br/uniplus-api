namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

public sealed class AusenciaNaEtapaTests
{
    [Fact]
    public void Ausencia_FaltouNaEtapaCitada_Atinge()
    {
        Guid etapa = Guid.NewGuid();
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(etapa, null, true)]);

        EliminacoesNaEtapa.Ausencia(new(etapa), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void Ausencia_PresenteNaEtapaCitada_NaoAtinge()
    {
        Guid etapa = Guid.NewGuid();
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(etapa, null, false)]);

        EliminacoesNaEtapa.Ausencia(new(etapa), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void Ausencia_EtapaForaDaLista_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(Guid.NewGuid(), null, true)]);

        EliminacoesNaEtapa.Ausencia(new(Guid.NewGuid()), avaliacao).Should().BeFalse();
    }
}
