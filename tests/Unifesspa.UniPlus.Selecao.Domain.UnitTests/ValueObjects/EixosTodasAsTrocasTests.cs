namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EixosTodasAsTrocasTests
{
    [Fact]
    public void Trocas_DuasVersoes_OrdenaPorEixoEDistingueValoresPublicados()
    {
        EixosDoItemCongelado novo = new("TEXTO", "CATALOGO", null, "PESSOAL", "LEGAL", "Finalidade");
        EixosDoItemCongelado primeira = novo with { Formato = "A", TipoDeCampo = "DATA" };
        EixosDoItemCongelado segunda = novo with { Formato = "A", TipoDeCampo = "NUMERO" };

        EixosDoItemCongelado.Trocas("DADO", [primeira, segunda], novo).Should().Equal(
            new TrocaDeEixo("DADO", "tipo de campo", "DATA"), new TrocaDeEixo("DADO", "tipo de campo", "NUMERO"),
            new TrocaDeEixo("DADO", "formato", "A"));
    }
}
