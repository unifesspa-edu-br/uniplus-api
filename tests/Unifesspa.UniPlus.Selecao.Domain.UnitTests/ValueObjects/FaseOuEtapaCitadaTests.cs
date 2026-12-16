namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class FaseOuEtapaCitadaTests
{
    [Fact]
    public void ComParteRecusada_FaseNomeada_CitaNome()
    {
        FaseOuEtapaCitada fase = FaseOuEtapaCitada.DaFase("Inscrição", 1);
        FaseOuEtapaCitada.ComParteRecusada("Pendente", [fase]).Should()
            .Be("Pendente (fases com declaração recusada: \"Inscrição\")");
    }

    [Fact]
    public void ComParteRecusada_EtapaNomeada_CitaNome()
    {
        FaseOuEtapaCitada etapa = FaseOuEtapaCitada.DaEtapa("Prova", 1);
        FaseOuEtapaCitada.ComParteRecusada("Pendente", [etapa]).Should()
            .Be("Pendente (etapas com declaração recusada: \"Prova\")");
    }

    [Fact]
    public void Eco_NomeComInvisivelELongo_SubstituiECorta()
    {
        string nome = "A\n" + new string('b', 40);
        FaseOuEtapaCitada.Eco("etapas", [FaseOuEtapaCitada.DaEtapa(nome)]).Should()
            .Be($" (etapas: \"A?{new string('b', 38)}…\")");
    }

    [Fact]
    public void ComParteRecusada_PartesInteiras_CitaPosicoes()
    {
        FaseOuEtapaCitada.ComParteRecusada("Pendente", [
            FaseOuEtapaCitada.EtapaRecusadaPorInteira(2), FaseOuEtapaCitada.FaseRecusadaPorInteira(1)]).Should()
            .Be("Pendente (fases com declaração recusada: fase na posição 1 da lista de fases do documento)" +
                " (etapas com declaração recusada: etapa na posição 2 da lista de etapas do documento)");
    }

    [Fact]
    public void ComParteRecusada_PartesMisturadas_OrdenaEDeduplica()
    {
        FaseOuEtapaCitada fase = FaseOuEtapaCitada.DaFase("Segunda", 2);
        FaseOuEtapaCitada.ComParteRecusada("Pendente", [
            FaseOuEtapaCitada.EtapaRecusadaPorInteira(3), fase, FaseOuEtapaCitada.DaEtapa("Prova", 1),
            FaseOuEtapaCitada.DaFase("Primeira", 1), fase, FaseOuEtapaCitada.FaseRecusadaPorInteira(2)]).Should()
            .Be("Pendente (fases com declaração recusada: \"Primeira\"; \"Segunda\"; fase na posição 2 da lista de fases do documento)" +
                " (etapas com declaração recusada: \"Prova\"; etapa na posição 3 da lista de etapas do documento)");
    }

    [Fact]
    public void DaFase_SemNomeNemPosicao_Recusa() =>
        FluentActions.Invoking(() => FaseOuEtapaCitada.DaFase(null)).Should().Throw<ArgumentException>();

    [Fact]
    public void DaEtapa_SemNomeNemPosicao_Recusa() =>
        FluentActions.Invoking(() => FaseOuEtapaCitada.DaEtapa(null)).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FaseRecusadaPorInteira_PosicaoAbaixoDeUm_Recusa(int posicao) =>
        FluentActions.Invoking(() => FaseOuEtapaCitada.FaseRecusadaPorInteira(posicao)).Should().Throw<ArgumentOutOfRangeException>();
    [Fact]
    public void ComParteRecusada_MesmoNomeEmOrdensDiferentes_CitaUmaVezNaPrimeiraOrdem()
    {
        FaseOuEtapaCitada.ComParteRecusada("Pendente", [
            FaseOuEtapaCitada.DaFase("Igual", 3), FaseOuEtapaCitada.DaFase("Outra", 2),
            FaseOuEtapaCitada.DaFase("Igual", 1)]).Should()
            .Be("Pendente (fases com declaração recusada: \"Igual\"; \"Outra\")");
    }
}
