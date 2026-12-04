namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests.TextoFormatado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

public sealed class TrechosDoTextoFormatadoTests
{
    [Theory]
    [InlineData("**forte** e &amp;", 0)]
    [InlineData("`código`", 1)]
    public void Conferir_Exemplo_RetornaQuantidadeEsperada(string texto, int quantidade)
    {
        new ConferenciaDoTextoFormatado().Conferir(texto).Should().HaveCount(quantidade);
    }
}
