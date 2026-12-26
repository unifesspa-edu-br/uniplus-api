namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class DeclaracaoDaBancaQueJulgaORecursoTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("PROPRIA_BANCA", BancaQueJulgaORecurso.PropriaBanca)]
    [InlineData("OUTRA_BANCA_DA_ANALISE", BancaQueJulgaORecurso.OutraBancaDaAnalise)]
    public void Ler_CodigoConhecidoOuAusente_ConservaDeclaracao(string? codigo, BancaQueJulgaORecurso? esperado)
    {
        Result<BancaQueJulgaORecurso?> resultado = DeclaracaoDaBancaQueJulgaORecurso.Ler(codigo);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().Be(esperado);
    }

    [Fact]
    public void Ler_CodigoDesconhecido_Recusa()
    {
        Result<BancaQueJulgaORecurso?> resultado = DeclaracaoDaBancaQueJulgaORecurso.Ler("OUTRA");
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(BancaErrorCodes.BancaQueJulgaORecursoInvalida);
    }
}
