namespace Unifesspa.UniPlus.Regras.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class EscopoDadoCodigosTests
{
    [Fact]
    public void Codigos_ValoresDeclarados_ResolvemNosDoisSentidos()
    {
        (EscopoDado Valor, string Codigo)[] pares =
        [
            (EscopoDado.Candidato, "CANDIDATO"),
            (EscopoDado.MembroGrupo, "MEMBRO_GRUPO"),
        ];
        CatalogoDe<EscopoDado>.Valores().Should().Equal(pares.Select(static par => par.Valor));
        foreach ((EscopoDado valor, string codigo) in pares)
        {
            valor.Codigo().Should().Be(codigo);
            CatalogoDe<EscopoDado>.TentarObter(codigo, out EscopoDado obtido).Should().BeTrue();
            obtido.Should().Be(valor);
        }
    }
}
