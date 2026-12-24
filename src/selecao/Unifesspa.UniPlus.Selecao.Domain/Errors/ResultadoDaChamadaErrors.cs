namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As recusas do resultado preliminar consolidado por chamada, com o texto que a pessoa lê.</summary>
public static class ResultadoDaChamadaErrors
{
    /// <summary>A recusa única de quem não alcança o resultado: não diz qual parte do pedido não existe nem se falta permissão.</summary>
    public static DomainError NaoEncontrado() => new(ResultadoDaChamadaErrorCodes.NaoEncontrado,
        "Não há resultado preliminar para esta chamada, ou você não tem acesso a ele.");
}
