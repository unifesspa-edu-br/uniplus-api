namespace Unifesspa.UniPlus.Configuracao.Application.Commands;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

internal static class GravacaoDoCadastro
{
    public static async Task<Result> SalvarTraduzindoCorridaAsync(
        IUnitOfWork unitOfWork, Func<Exception, DomainError?> traduzir, CancellationToken cancellationToken)
    {
        DomainError? recusa = await SalvarOuDevolverRecusaAsync(unitOfWork, traduzir, cancellationToken).ConfigureAwait(false);
        return recusa is null ? Result.Success() : Result.Failure(recusa);
    }

    public static async Task<Result> SalvarTraduzindoCorridaNoCampoAsync(
        IUnitOfWork unitOfWork, Func<Exception, FieldError?> traduzir, CancellationToken cancellationToken)
    {
        FieldError? recusa = await SalvarOuDevolverRecusaAsync(unitOfWork, traduzir, cancellationToken).ConfigureAwait(false);
        return recusa is null ? Result.Success() : Result.ValidationFailure([recusa]);
    }

    // O descarte evita que o salvamento do outbox repita a gravação recusada (ADR-0119).
    public static async Task<TRecusa?> SalvarOuDevolverRecusaAsync<TRecusa>(
        IUnitOfWork unitOfWork, Func<Exception, TRecusa?> traduzir, CancellationToken cancellationToken)
        where TRecusa : class
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception excecao) when (traduzir(excecao) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return recusa;
        }
    }
}
