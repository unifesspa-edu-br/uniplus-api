namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

public static class ConfirmacaoDoEmailErrors
{
    public static DomainError AguardeParaNovoCodigo() => new(
        ConfirmacaoDoEmailErrorCodes.AguardeParaNovoCodigo, "Aguarde para pedir um novo código.");
}
