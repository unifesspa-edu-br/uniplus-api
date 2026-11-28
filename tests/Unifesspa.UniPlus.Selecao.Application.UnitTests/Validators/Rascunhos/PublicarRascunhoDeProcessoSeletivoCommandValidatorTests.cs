namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Validators.Rascunhos;

using AwesomeAssertions;

using FluentValidation.Results;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Validators.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A forma do pedido de publicação do rascunho: o que o formato pode recusar vira recusa antes de qualquer leitura do documento;
/// o que depende do documento ou do ato ausente fica para a conferência única.
/// </summary>
public sealed class PublicarRascunhoDeProcessoSeletivoCommandValidatorTests
{
    private readonly PublicarRascunhoDeProcessoSeletivoCommandValidator _validator = new();

    private static PublicarRascunhoDeProcessoSeletivoCommand Valido(EditalDeclarado? edital = null, DadosDoAto? ato = null, Guid? id = null) => new(
        id ?? Guid.CreateVersion7(),
        PrecondicaoIfMatch.DeTags(["\"1\""]),
        edital ?? new EditalDeclarado("001/2026", null, null, Guid.CreateVersion7(), null),
        ato ?? new DadosDoAto("CEPS", "EDITAL", 2026, new DateOnly(2026, 3, 13), "Diretor do CEPS", "EDITAL_ABERTURA"));

    [Fact(DisplayName = "O pedido completo é aceito")]
    public void Valido_Aceita() => _validator.Validate(Valido()).IsValid.Should().BeTrue();

    [Fact(DisplayName = "O identificador vazio do rascunho é recusado")]
    public void IdentificadorVazio_Recusa()
    {
        ValidationResult resultado = _validator.Validate(Valido(id: Guid.Empty));

        resultado.Errors.Should().ContainSingle(e => e.PropertyName == nameof(PublicarRascunhoDeProcessoSeletivoCommand.Id));
    }

    [Fact(DisplayName = "O número do edital acima do tamanho da coluna é recusado, para não falhar só na gravação")]
    public void NumeroAcimaDoLimite_Recusa()
    {
        ValidationResult resultado = _validator.Validate(Valido(new EditalDeclarado(new string('9', 61), null, null, Guid.CreateVersion7(), null)));

        resultado.Errors.Should().ContainSingle(e => e.PropertyName == "Edital.Numero");
    }

    [Fact(DisplayName = "O item nulo na lista de anexos é recusado como corpo malformado")]
    public void AnexoNulo_Recusa()
    {
        ValidationResult resultado = _validator.Validate(Valido(new EditalDeclarado(null, null, null, Guid.CreateVersion7(), [null!])));

        resultado.Errors.Should().ContainSingle().Which.PropertyName.Should().StartWith("Edital.Anexos");
    }

    [Fact(DisplayName = "O ano do ato igual a zero é recusado pelo mesmo validador do ato da publicação")]
    public void AnoDoAtoZero_Recusa()
    {
        ValidationResult resultado = _validator.Validate(Valido(ato: new DadosDoAto("CEPS", "EDITAL", 0, new DateOnly(2026, 3, 13), "Diretor do CEPS", "EDITAL_ABERTURA")));

        resultado.Errors.Should().Contain(e => e.PropertyName.EndsWith(nameof(DadosDoAto.Ano), StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O ato ausente não é do validador: a conferência do ato o recusa junto das demais causas")]
    public void AtoAusente_NaoERecusadoAqui()
    {
        PublicarRascunhoDeProcessoSeletivoCommand sem = Valido() with { Ato = null };

        _validator.Validate(sem).IsValid.Should().BeTrue();
    }
}
