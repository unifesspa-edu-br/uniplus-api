namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.Email;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Email;

public sealed class IdentificadorDoPedidoDeEmailTests
{
    [Fact(DisplayName = "Os mesmos componentes dão sempre o mesmo identificador, o já gravado nos pedidos emitidos")]
    public void De_ComponentesConhecidos_TemValorFixo()
    {
        Guid identificador = IdentificadorDoPedidoDeEmail.De(
            "PERMISSOES_REMOVIDAS",
            "0190a1b2c3d47e5f8a9b0c1d2e3f4a5b",
            string.Empty,
            "https://idp.test/realms/unifesspa",
            "rebeca.lima");

        identificador.Should().Be(Guid.Parse("a1e4e28d-605a-87d0-ab8a-77df9d23588c"));
    }

    [Fact(DisplayName = "Componentes que só se distinguem pela divisão do texto dão identificadores diferentes")]
    public void De_MesmoTextoDivididoDeOutroModo_DaOutroIdentificador() =>
        IdentificadorDoPedidoDeEmail.De("ab", "c").Should().NotBe(IdentificadorDoPedidoDeEmail.De("a", "bc"));

    [Fact(DisplayName = "A ordem dos componentes compõe o identificador")]
    public void De_ComponentesEmOutraOrdem_DaOutroIdentificador() =>
        IdentificadorDoPedidoDeEmail.De("a", "b").Should().NotBe(IdentificadorDoPedidoDeEmail.De("b", "a"));
}
