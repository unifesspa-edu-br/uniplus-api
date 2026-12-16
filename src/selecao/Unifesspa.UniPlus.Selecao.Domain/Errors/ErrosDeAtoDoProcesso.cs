namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

public static class ErrosDeAtoDoProcesso
{
    public static DomainError NaoEncontrado() => new(AtoDoProcessoErrorCodes.NaoEncontrado, "Ato do processo não encontrado.");
}
