namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Validators;

using AwesomeAssertions;

using FluentValidation.Results;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Validators.ProcessosSeletivos;

public sealed class DefinirOpcoesDoDadoCommandValidatorTests
{
    [Fact(DisplayName = "Validator aceita lista vazia e quantidades omitidas: as regras delas são do agregado")]
    public void Aceita_ListaVaziaSemQuantidades()
    {
        ValidationResult result = new DefinirOpcoesDoDadoCommandValidator()
            .Validate(new DefinirOpcoesDoDadoCommand(Guid.CreateVersion7(), "EDICOES_DO_ENEM", []));

        result.IsValid.Should().BeTrue();
    }

    [Fact(DisplayName = "Validator não repete as regras das quantidades, que ficam no agregado")]
    public void Aceita_QuantidadesForaDosLimites()
    {
        ValidationResult result = new DefinirOpcoesDoDadoCommandValidator()
            .Validate(new DefinirOpcoesDoDadoCommand(Guid.CreateVersion7(), "EDICOES_DO_ENEM", [new("2025", "2025")], -1, 0));

        result.IsValid.Should().BeTrue();
    }

    [Fact(DisplayName = "Validator recusa juntos o processo vazio, o dado vazio e a opção nula")]
    public void Rejeita_ProcessoDadoEOpcaoNulaJuntos()
    {
        ValidationResult result = new DefinirOpcoesDoDadoCommandValidator()
            .Validate(new DefinirOpcoesDoDadoCommand(Guid.Empty, "", [new("2025", "2025"), null!]));

        result.Errors.Select(static e => e.PropertyName).Should().Equal("ProcessoSeletivoId", "DadoCodigo", "Opcoes[1]");
    }
}
