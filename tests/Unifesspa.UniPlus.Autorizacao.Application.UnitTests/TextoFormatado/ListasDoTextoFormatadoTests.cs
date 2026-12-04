namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests.TextoFormatado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

public sealed class ListasDoTextoFormatadoTests
{
    [Theory]
    [InlineData("- a\n  - b\n    - c\n      - d", 0)]
    public void Conferir_Exemplo_RetornaQuantidadeEsperada(string texto, int quantidade)
    {
        new ConferenciaDoTextoFormatado().Conferir(texto).Should().HaveCount(quantidade);
    }
}
