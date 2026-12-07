namespace Unifesspa.UniPlus.Configuracao.Application.Commands;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

internal static class GravacaoDoCadastro
{
    public static async Task<Result> SalvarTraduzindoCorridaAsync(
        IUnitOfWork unitOfWork, Func<Exception, DomainError?> traduzir, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (traduzir(excecao) is { } conflito)
        {
            // O salvamento automático do Wolverine repetiria a gravação sem descartar as alterações.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(conflito);
        }
    }
}
