namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class FormularioDosParametrosDoRecursoTests
{
    private static readonly ParametrosDeclaradosDoRecurso Valido = ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Conferir_FormularioEmBranco_NaoInformado(string? codigo) =>
        (Valido with { FormularioCodigo = codigo }).Conferir().Conferidos!.FormularioCodigo.Should().BeNull();

    [Fact]
    public void Conferir_FormularioValido_ConservaCodigo() =>
        (Valido with { FormularioCodigo = "RECURSO_PROVA" }).Conferir().Conferidos!.FormularioCodigo!.Valor.Should().Be("RECURSO_PROVA");

    [Fact]
    public void Conferir_FormularioInvalido_RecusaFormatoSemRepetirValor()
    {
        RecusaDosParametrosDoRecurso recusa = (Valido with { FormularioCodigo = "valorInvalido" }).Conferir().Recusas.Single();
        recusa.Campo.Should().Be("formularioCodigo");
        recusa.CodigoDeValidacao.Should().Be(CodigosDeValidacao.Formato);
        recusa.Mensagem.Should().NotContain("valorInvalido");
    }
}
