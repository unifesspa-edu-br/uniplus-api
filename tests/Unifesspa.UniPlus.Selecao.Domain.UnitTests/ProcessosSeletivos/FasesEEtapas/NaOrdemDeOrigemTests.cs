namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Xunit;

/// <summary>
/// A conferência percorre a lista na ordem em que o autor a escreveu, mas aponta cada item pela posição canônica: a origem
/// entrega as posições canônicas já na ordem do documento.
/// </summary>
public sealed class NaOrdemDeOrigemTests
{
    [Fact(DisplayName = "A origem identidade devolve as posições canônicas em sequência")]
    public void Identidade_DevolveEmSequencia()
    {
        OrigemNoDocumento.Identidade.NaOrdemDeOrigem("fases", 4).Should().Equal(0, 1, 2, 3);
    }

    [Fact(DisplayName = "A lista que veio reordenada devolve as posições canônicas na ordem do documento")]
    public void ListaReordenada_DevolveNaOrdemDoDocumento()
    {
        // O documento trouxe Beatriz, Ana e Carlos; a ordem canônica é alfabética: Ana (veio em 1), Beatriz (veio em 0), Carlos (veio em 2).
        OrigemNoDocumento origem = OrigemNoDocumento.DaLista(
            "fases",
            [("Beatriz", 0), ("Ana", 1), ("Carlos", 2)],
            static itens => itens.OrderBy(static nome => nome, StringComparer.Ordinal),
            []);

        origem.NaOrdemDeOrigem("fases", 3).Should().Equal(1, 0, 2);
    }

    [Fact(DisplayName = "A lista que a origem não guarda sai na ordem canônica, mesmo havendo outra lista reordenada")]
    public void ListaAusenteNaOrigem_DevolveEmSequencia()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.DaLista(
            "fases",
            [("Beatriz", 0), ("Ana", 1)],
            static itens => itens.OrderBy(static nome => nome, StringComparer.Ordinal),
            []);

        origem.NaOrdemDeOrigem("etapas", 3).Should().Equal(0, 1, 2);
    }

    [Fact(DisplayName = "A lista sem itens devolve nenhuma posição")]
    public void QuantidadeZero_DevolveVazio()
    {
        OrigemNoDocumento.Identidade.NaOrdemDeOrigem("fases", 0).Should().BeEmpty();
    }
}
