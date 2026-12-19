namespace Unifesspa.UniPlus.Kernel.UnitTests.Domain.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class NotaFinalTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(5.5)]
    [InlineData(10)]
    [InlineData(100)]
    public void Criar_DadoValorValido_DeveRetornarSucesso(decimal valor)
    {
        Result<NotaFinal> resultado = NotaFinal.Criar(valor);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Valor.Should().Be(Math.Round(valor, 4));
    }

    [Fact]
    public void Criar_DadoValorNegativo_DeveRetornarFailure()
    {
        Result<NotaFinal> resultado = NotaFinal.Criar(-0.01m);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("NotaFinal.Negativa");
    }

    [Fact]
    public void Criar_ComMaisDeQuatroCasas_Recusa()
    {
        Result<NotaFinal> resultado = NotaFinal.Criar(1.23456m);

        resultado.Error!.Code.Should().Be("NotaFinal.CasasAlemDaEscala");
    }

    [Theory]
    [InlineData("1.2345")]
    [InlineData("1.23450")]
    public void Criar_ComAteQuatroCasas_Aceita(string texto)
    {
        decimal valor = decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);
        NotaFinal.Criar(valor).Value!.Valor.Should().Be(valor);
    }

    [Fact]
    public void ToString_DeveRetornarFormatoF4EmInvariantCulture()
    {
        NotaFinal nota = NotaFinal.Criar(8.5m).Value!;

        nota.ToString().Should().Be("8.5000");
    }
}
