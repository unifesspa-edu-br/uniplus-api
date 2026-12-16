namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class CondicaoDoPublicoDaEtapaTests
{
    private static PredicadoDnf Condicao(string dado, string valor) => EntradaDeRegras.Predicado(
        [[new CondicaoPrecondicaoInput(dado, "IGUAL", JsonSerializer.SerializeToElement(valor))]]).Value!;

    [Fact]
    public void DefinirCondicaoDoPublico_CondicoesDiferentes_SubstituiEDevolveNaDeclaracao()
    {
        EtapaProcesso etapa = ApoioEtapaVinculadaAFase.Etapa("Prova", null);
        PredicadoDnf primeira = Condicao("COR_RACA", "PARDA");
        PredicadoDnf segunda = Condicao("MODALIDADE", "AC");
        etapa.DefinirCondicaoDoPublico(primeira);
        etapa.Declaracao().CondicaoDoPublico.Should().BeSameAs(primeira);
        etapa.DefinirCondicaoDoPublico(segunda);
        etapa.CondicaoDoPublico.Should().BeSameAs(segunda);
    }

    [Fact]
    public void DefinirCondicaoDoPublico_MesmoConteudo_ConservaInstancia()
    {
        EtapaProcesso etapa = ApoioEtapaVinculadaAFase.Etapa("Prova", null);
        PredicadoDnf primeira = Condicao("COR_RACA", "PARDA");
        etapa.DefinirCondicaoDoPublico(primeira);
        etapa.DefinirCondicaoDoPublico(Condicao("COR_RACA", "PARDA"));
        etapa.CondicaoDoPublico.Should().BeSameAs(primeira);
    }

    [Fact]
    public void DefinirCondicaoDoPublico_Ausente_ConservaAusencia()
    {
        EtapaProcesso etapa = ApoioEtapaVinculadaAFase.Etapa("Prova", null);
        etapa.CondicaoDoPublico.Should().BeNull();
        etapa.DefinirCondicaoDoPublico(Condicao("COR_RACA", "PARDA"));
        etapa.DefinirCondicaoDoPublico(null);
        etapa.Declaracao().CondicaoDoPublico.Should().BeNull();
    }
}
