namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ParteInformadaDoRetornoTests
{
    [Fact]
    public void Ler_ValoresValidos_DevolveParte()
    {
        Guid envio = Guid.NewGuid();
        (ParteInformadaDoRetorno? Parte, IReadOnlyList<FieldError> Recusas) resultado = ParteInformadaDoRetorno.Ler(envio.ToString(), "1");
        resultado.Parte.Should().Be(new ParteInformadaDoRetorno(envio, 1));
        resultado.Recusas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("valor-invalido")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Ler_EnvioInvalido_RecusaCampoDoEnvio(string? envio)
    {
        (ParteInformadaDoRetorno? Parte, IReadOnlyList<FieldError> Recusas) resultado = ParteInformadaDoRetorno.Ler(envio, "1");
        resultado.Parte.Should().BeNull();
        resultado.Recusas.Should().ContainSingle().Which.Field.Should().Be("envioId");
        resultado.Recusas[0].Error.Code.Should().Be(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada);
        if (!string.IsNullOrEmpty(envio)) resultado.Recusas[0].Error.Message.Should().NotContain(envio);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("valor-invalido")]
    [InlineData("0")]
    [InlineData("-1")]
    public void Ler_NumeroInvalido_RecusaCampoDaParte(string? numero)
    {
        (ParteInformadaDoRetorno? Parte, IReadOnlyList<FieldError> Recusas) resultado = ParteInformadaDoRetorno.Ler(Guid.NewGuid().ToString(), numero);
        resultado.Parte.Should().BeNull();
        resultado.Recusas.Should().ContainSingle().Which.Field.Should().Be("numeroDaParte");
        resultado.Recusas[0].Error.Code.Should().Be(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada);
        if (!string.IsNullOrEmpty(numero)) resultado.Recusas[0].Error.Message.Should().NotContain(numero);
    }

    [Fact]
    public void Ler_AmbosAusentes_AcumulaRecusasNaOrdem()
    {
        (ParteInformadaDoRetorno? Parte, IReadOnlyList<FieldError> Recusas) resultado = ParteInformadaDoRetorno.Ler(null, null);
        resultado.Recusas.Select(r => r.Field).Should().Equal("envioId", "numeroDaParte");
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(Enumerable.Repeat(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, 2));
    }
}
