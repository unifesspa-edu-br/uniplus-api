namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Validators;

using AwesomeAssertions;

using FluentValidation.Results;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Validators.ProcessosSeletivos;

public sealed class CondicaoGatilhoInputValidatorTests
{
    private static ValidationResult Validar(int? clausula) =>
        new CondicaoGatilhoInputValidator().Validate(new CondicaoGatilhoInput(clausula, "MODALIDADE", "IGUAL", "AC"));

    [Fact(DisplayName = "A cláusula ausente é recusada com a mensagem de cláusula obrigatória")]
    public void ClausulaAusente_Recusa()
    {
        ValidationResult resultado = Validar(null);

        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Informe a cláusula da condição.");
    }

    [Theory(DisplayName = "A cláusula informada é aceita pelo validador, inclusive zero e a negativa, que é do agregado")]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void ClausulaInformada_Aceita(int clausula) =>
        Validar(clausula).IsValid.Should().BeTrue();

    [Theory(DisplayName = "O dado da condição ausente, nulo, vazio ou em branco é recusado no campo do dado")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DadoAusente_RecusaOCampo(string? dado)
    {
        ValidationResult resultado = new CondicaoGatilhoInputValidator().Validate(new CondicaoGatilhoInput(0, dado, "IGUAL", "AC"));

        resultado.Errors.Select(static e => e.PropertyName).Should().Equal(nameof(CondicaoGatilhoInput.Dado));
    }

    [Theory(DisplayName = "O valor da condição ausente, nulo, vazio ou em branco é recusado no campo do valor")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValorAusente_RecusaOCampo(string? valor)
    {
        ValidationResult resultado = new CondicaoGatilhoInputValidator().Validate(new CondicaoGatilhoInput(0, "MODALIDADE", "IGUAL", valor));

        resultado.Errors.Select(static e => e.PropertyName).Should().Equal(nameof(CondicaoGatilhoInput.Valor));
    }

    [Fact(DisplayName = "Cláusula, dado, operador e valor ausentes são recusados na mesma resposta, um por campo")]
    public void CamposAusentes_Acumulam()
    {
        ValidationResult resultado = new CondicaoGatilhoInputValidator().Validate(new CondicaoGatilhoInput(null, null, "XPTO", null));

        resultado.Errors.Select(static e => e.PropertyName).Should().Equal(
            nameof(CondicaoGatilhoInput.Clausula), nameof(CondicaoGatilhoInput.Dado), nameof(CondicaoGatilhoInput.Operador), nameof(CondicaoGatilhoInput.Valor));
    }
}
