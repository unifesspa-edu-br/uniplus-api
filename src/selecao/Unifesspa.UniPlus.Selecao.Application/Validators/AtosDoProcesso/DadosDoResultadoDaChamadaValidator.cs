namespace Unifesspa.UniPlus.Selecao.Application.Validators.AtosDoProcesso;

using Commands.AtosDoProcesso;

using FluentValidation;

/// <summary>Valida os dados comuns aos resultados de uma chamada.</summary>
public abstract class DadosDoResultadoDaChamadaValidator<T> : DadosDoAtoPublicadoValidator<T>
    where T : IDadosDoResultadoDaChamada
{
    protected DadosDoResultadoDaChamadaValidator()
    {
        RuleFor(x => x.ChamadaId).NotEmpty().WithMessage("Id da chamada é obrigatório.");
        RuleFor(x => x.ProdutoId).NotEmpty().WithMessage("Id do resultado é obrigatório.");
    }
}
