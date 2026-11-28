namespace Unifesspa.UniPlus.Selecao.Application.Validators.Rascunhos;

using Commands.Rascunhos;

using FluentValidation;

using ProcessosSeletivos;

public sealed class PublicarRascunhoDeProcessoSeletivoCommandValidator : AbstractValidator<PublicarRascunhoDeProcessoSeletivoCommand>
{
    // Espelha a coluna varchar(60) de EditalConfiguration.Numero: acima disso o erro só apareceria na gravação, nunca como 422.
    private const int NumeroMaxLength = 60;

    public PublicarRascunhoDeProcessoSeletivoCommandValidator()
    {
        RegrasDoAto();
        RegrasDoRascunho();
        RegrasDoEdital();
    }

    // O bloco documental do ato é validado antes de qualquer escrita; o bloco ausente é recusado na conferência do ato, junto das demais causas.
    private void RegrasDoAto() =>
        RuleFor(x => x.Ato)
            .SetValidator(new DadosDoAtoValidator()!);

    private void RegrasDoRascunho() =>
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Id do rascunho é obrigatório.");

    private void RegrasDoEdital()
    {
        RuleFor(x => x.Edital.Numero)
            .MaximumLength(NumeroMaxLength)
            .WithMessage($"Número do Edital deve ter no máximo {NumeroMaxLength} caracteres.");

        // A lista é opcional, mas um item nulo dentro dela é corpo malformado: recusado aqui, antes de o tratador tentar lê-lo.
        RuleForEach(x => x.Edital.Anexos)
            .NotNull()
            .WithMessage("Item da lista de anexos não pode ser nulo.");
    }
}
