namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class FaseOuEtapaCitadaListaTests
{
    [Fact]
    public void ComParteRecusada_ListasInteiras_CitaCadaLista()
    {
        FaseOuEtapaCitada.ComParteRecusada("Pendente", [
            FaseOuEtapaCitada.ListaDeFasesRecusada(), FaseOuEtapaCitada.ListaDeEtapasRecusada()]).Should()
            .Be("Pendente (fases com declaração recusada: lista de fases do documento)" +
                " (etapas com declaração recusada: lista de etapas do documento)");
    }

    [Fact]
    public void Eco_FormasMisturadas_OrdenaListaPorUltimo()
    {
        FaseOuEtapaCitada.Eco(FaseOuEtapaCitada.RotuloDasFasesRecusadas, [
            FaseOuEtapaCitada.ListaDeFasesRecusada(), FaseOuEtapaCitada.FaseRecusadaPorInteira(3),
            FaseOuEtapaCitada.DaFase("Inscrição")]).Should()
            .Be(" (fases com declaração recusada: \"Inscrição\"; fase na posição 3 da lista de fases do documento; lista de fases do documento)");
    }

    [Fact]
    public void DaFase_SoComOrdem_Recusa() =>
        FluentActions.Invoking(() => FaseOuEtapaCitada.DaFase(null, 1)).Should().Throw<ArgumentException>();

    [Fact]
    public void ComParteRecusada_ListasRepetidas_CitaCadaTipoUmaVez()
    {
        FaseOuEtapaCitada[] listas = [FaseOuEtapaCitada.ListaDeFasesRecusada(), FaseOuEtapaCitada.ListaDeFasesRecusada(),
            FaseOuEtapaCitada.ListaDeEtapasRecusada(), FaseOuEtapaCitada.ListaDeEtapasRecusada()];
        listas.Distinct().Should().HaveCount(2);
        FaseOuEtapaCitada.ComParteRecusada("", listas).Should()
            .Be(" (fases com declaração recusada: lista de fases do documento) (etapas com declaração recusada: lista de etapas do documento)");
    }
}
