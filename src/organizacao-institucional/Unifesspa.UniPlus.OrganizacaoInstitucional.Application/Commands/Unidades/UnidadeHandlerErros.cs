namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Unidades;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;

/// <summary>As recusas que os handlers da Unidade devolvem por regra de negócio.</summary>
internal static class UnidadeHandlerErros
{
    internal static DomainError NaoEncontrada() =>
        new(UnidadeErrorCodes.NaoEncontrada, "Unidade não encontrada.");

    internal static FieldError SlugJaExiste() =>
        new("slug", new DomainError(UnidadeErrorCodes.SlugJaExiste, "Já existe uma Unidade viva com este slug."));

    internal static FieldError SiglaJaExiste() =>
        new("sigla", new DomainError(UnidadeErrorCodes.SiglaJaExiste, "Já existe uma Unidade viva com esta sigla."));

    internal static FieldError CodigoJaExiste() =>
        new("codigo", new DomainError(UnidadeErrorCodes.CodigoJaExiste, "Já existe uma Unidade viva com este código."));

    internal static DomainError SuperiorNaoEncontrado() =>
        new(UnidadeErrorCodes.SuperiorNaoEncontrado, "A Unidade superior informada não foi encontrada.");

    internal static DomainError SuperiorIgualAUnidade() =>
        new(UnidadeErrorCodes.SuperiorFormaCiclo, "Uma Unidade não pode ser superior de si mesma.");

    internal static DomainError SuperiorDescendenteDaUnidade() =>
        new(
            UnidadeErrorCodes.SuperiorFormaCiclo,
            "A Unidade superior informada é descendente da Unidade sendo editada — formaria ciclo na hierarquia.");

    internal static DomainError RemocaoBloqueadaPorSubordinadas() =>
        new(
            UnidadeErrorCodes.RemocaoBloqueadaPorSubordinadas,
            "Não é possível remover uma Unidade que possui unidades subordinadas ativas.");

    internal static DomainError RemocaoBloqueadaPorInstituicao() =>
        new(
            UnidadeErrorCodes.RemocaoBloqueadaPorInstituicao,
            "Não é possível remover uma Unidade que é raiz de uma Instituição.");
    internal static DomainError RemocaoBloqueadaPorProcessoSeletivo(string sigla, string relacao) =>
        new(UnidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo,
            $"A unidade {sigla} não pode ser excluída porque é citada por {relacao}.");
}
