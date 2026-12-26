namespace Unifesspa.UniPlus.Selecao.Application.Validators.AtosDoProcesso;

using Commands.AtosDoProcesso;

using FluentValidation;

/// <summary>Valida o formato do comando de publicação do resultado de uma chamada antes de qualquer conferência.</summary>
public sealed class PublicarResultadoPreliminarDaChamadaCommandValidator : DadosDoAtoPublicadoValidator<PublicarResultadoPreliminarDaChamadaCommand>
{
    public PublicarResultadoPreliminarDaChamadaCommandValidator()
    {
        RuleFor(x => x.ChamadaId)
            .NotEmpty()
            .WithMessage("Id da chamada é obrigatório.");

        RuleFor(x => x.ProdutoId)
            .NotEmpty()
            .WithMessage("Id do resultado é obrigatório.");
    }
}
