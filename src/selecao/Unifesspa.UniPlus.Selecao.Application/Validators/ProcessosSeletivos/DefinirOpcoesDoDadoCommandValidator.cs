namespace Unifesspa.UniPlus.Selecao.Application.Validators.ProcessosSeletivos;

using Commands.ProcessosSeletivos;

using FluentValidation;

public sealed class DefinirOpcoesDoDadoCommandValidator : AbstractValidator<DefinirOpcoesDoDadoCommand>
{
    public DefinirOpcoesDoDadoCommandValidator()
    {
        RuleFor(x => x.ProcessoSeletivoId)
            .NotEmpty()
            .WithMessage("ProcessoSeletivoId é obrigatório.");

        RuleFor(x => x.DadoCodigo)
            .NotEmpty()
            .WithMessage("O código do dado é obrigatório.");

        // Os itens não podem ser nulos: o handler percorre a lista, e um item nulo estouraria como 500
        // em vez de um 4xx. A lista ausente é recusada pelo handler (422). A lista vazia e as quantidades
        // são regras do agregado, que as confere com o dado e a classificação do processo.
        RuleForEach(x => x.Opcoes)
            .NotNull()
            .WithMessage("Uma opção da lista não pode ser nula.");
    }
}
