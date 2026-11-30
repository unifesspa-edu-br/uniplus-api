namespace Unifesspa.UniPlus.Regras.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class OrigemDadoCodigosTests
{
    [Fact(DisplayName = "Cada origem do dado tem o código e o rótulo do contrato")]
    public void OrigemDado_CadaValor_TemCodigoERotuloDeclarados() =>
        Enum.GetValues<OrigemDado>()
            .ToDictionary(static valor => valor, static valor => (valor.Codigo(), valor.Rotulo()))
            .Should().Equal(new Dictionary<OrigemDado, (string, string)>
            {
                [OrigemDado.Calculado] = ("CALCULADO", "Calculado"),
                [OrigemDado.Declarado] = ("DECLARADO", "Declarado"),
                [OrigemDado.Integracao] = ("INTEGRACAO", "Integração"),
            });

    [Fact(DisplayName = "As origens do dado seguem a ordem de exibição e o código antigo ou desconhecido não é encontrado")]
    public void OrigemDado_Catalogo_SegueAOrdemDeDeclaracaoERecusaCodigoDesconhecido()
    {
        CatalogoDe<OrigemDado>.Valores().Should().Equal(OrigemDado.Calculado, OrigemDado.Declarado, OrigemDado.Integracao);
        CatalogoDe<OrigemDado>.TentarObter("DERIVADO", out _).Should().BeFalse();
        CatalogoDe<OrigemDado>.TentarObter("declarado", out _).Should().BeFalse();
        CatalogoDe<OrigemDado>.TentarObter(null, out _).Should().BeFalse();
    }
}
