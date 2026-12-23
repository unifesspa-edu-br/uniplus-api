namespace Unifesspa.UniPlus.Kernel.UnitTests.Domain.CodigosDeContrato;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public sealed class TamanhoMaximoNoContratoAttributeTests
{
    [Theory(DisplayName = "O tamanho máximo a partir de 1 é aceito")]
    [InlineData(1)]
    [InlineData(500)]
    public void Maximo_Valido_Guarda(int maximo) =>
        new TamanhoMaximoNoContratoAttribute(maximo).Maximo.Should().Be(maximo);

    [Theory(DisplayName = "O tamanho máximo zero ou negativo é recusado")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Maximo_Invalido_Recusa(int maximo) =>
        FluentActions.Invoking(() => new TamanhoMaximoNoContratoAttribute(maximo))
            .Should().Throw<ArgumentOutOfRangeException>();
}
