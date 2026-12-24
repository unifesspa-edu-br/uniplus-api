namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Pagination;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;

public sealed class NumeroDoCursorTests
{
    [Theory(DisplayName = "O número escrito no cursor é lido de volta")]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData(int.MaxValue)]
    public void Ler_NumeroEscrito_VoltaIgual(int numero) => NumeroDoCursor.Ler(NumeroDoCursor.Escrever(numero)).Should().Be(numero);

    [Theory(DisplayName = "O texto que não é um número inteiro sem sinal é defeito do cursor")]
    [InlineData("")]
    [InlineData(" 1")]
    [InlineData("-1")]
    [InlineData("1.234")]
    [InlineData("2147483648")]
    [InlineData("abc")]
    public void Ler_OutroTexto_EhDefeitoDoCursor(string texto) =>
        FluentActions.Invoking(() => NumeroDoCursor.Ler(texto)).Should().Throw<CursorAnchorMismatchException>();
}
