namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Recusas próprias da banca que confere os documentos e pede o reenvio, sem decidir.</summary>
public static class PreAnaliseErrors
{
    public static DomainError PrazoEncerrado() =>
        new(PreAnaliseErrorCodes.PrazoEncerrado, "O prazo do formulário terminou, e não é mais possível pedir ou rever reenvio.");
}
