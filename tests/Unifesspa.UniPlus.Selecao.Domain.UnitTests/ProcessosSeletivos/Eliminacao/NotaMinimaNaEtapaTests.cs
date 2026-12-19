namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

public sealed class NotaMinimaNaEtapaTests
{
    [Fact]
    public void NotaMinima_NotaAbaixoDoMinimo_Atinge()
    {
        Guid etapa = Guid.NewGuid();
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(etapa, 399.99m, false)]);

        EliminacoesNaEtapa.NotaMinima(new(etapa, 400m), avaliacao).Should().BeTrue();
    }

    [Fact]
    public void NotaMinima_NotaIgualAoMinimo_NaoAtinge()
    {
        Guid etapa = Guid.NewGuid();
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(etapa, 400m, false)]);

        EliminacoesNaEtapa.NotaMinima(new(etapa, 400m), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void NotaMinima_NotaNula_NaoAtinge()
    {
        Guid etapa = Guid.NewGuid();
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(etapa, null, false)]);

        EliminacoesNaEtapa.NotaMinima(new(etapa, 400m), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void NotaMinima_OutraEtapa_NaoAtinge()
    {
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(Guid.NewGuid(), 0m, false)]);

        EliminacoesNaEtapa.NotaMinima(new(Guid.NewGuid(), 400m), avaliacao).Should().BeFalse();
    }

    [Fact]
    public void NotaMinima_DuasEtapas_AvaliaCadaRegra()
    {
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        AvaliacaoParaEliminacao avaliacao = new([], null, [new(primeira, 399m, false), new(segunda, 500m, false)]);

        EliminacoesNaEtapa.NotaMinima(new(primeira, 400m), avaliacao).Should().BeTrue();
        EliminacoesNaEtapa.NotaMinima(new(segunda, 500m), avaliacao).Should().BeFalse();
    }
}
