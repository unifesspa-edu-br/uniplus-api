namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests.TextoFormatado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

public sealed class LinksDoTextoFormatadoTests
{
    [Theory]
    [InlineData("[x](ftp://exemplo.org)", 1)]
    [InlineData("[x](HTTPS://exemplo.org)", 0)]
    public void Conferir_Exemplo_RetornaQuantidadeEsperada(string texto, int quantidade)
    {
        new ConferenciaDoTextoFormatado().Conferir(texto).Should().HaveCount(quantidade);
    }
}
