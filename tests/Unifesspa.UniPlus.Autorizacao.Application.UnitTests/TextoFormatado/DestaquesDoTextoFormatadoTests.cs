namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests.TextoFormatado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

public sealed class DestaquesDoTextoFormatadoTests
{
    [Theory]
    [InlineData("> [!ERRO] texto", 1)]
    [InlineData("> [!SUCESSO]\n> pronto", 0)]
    public void Conferir_Exemplo_RetornaQuantidadeEsperada(string texto, int quantidade)
    {
        new ConferenciaDoTextoFormatado().Conferir(texto).Should().HaveCount(quantidade);
    }
}
