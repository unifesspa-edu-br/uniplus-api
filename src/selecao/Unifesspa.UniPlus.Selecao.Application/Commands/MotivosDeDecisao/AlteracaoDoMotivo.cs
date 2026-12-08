namespace Unifesspa.UniPlus.Selecao.Application.Commands.MotivosDeDecisao;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O percurso comum da edição, da desativação e da reativação: carrega o motivo, aplica a
/// operação do agregado e grava, traduzindo o conflito de concorrência otimista (ADR-0119).
/// </summary>
internal static class AlteracaoDoMotivo
{
    public static async Task<Result> AplicarAsync(
        Guid id,
        IReadOnlyList<FieldError> recusasDoPedido,
        Func<MotivoDeDecisao, Result> operacao,
        IMotivoDeDecisaoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        MotivoDeDecisao? motivo = await repository.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (motivo is null)
        {
            return SemMotivo(recusasDoPedido);
        }

        return await AplicarEGravarAsync(motivo, operacao, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AplicarEGravarAsync(
        MotivoDeDecisao motivo, Func<MotivoDeDecisao, Result> operacao, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result alteracao = operacao(motivo);
        if (alteracao.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return alteracao;
        }

        return await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static Result SemMotivo(IReadOnlyList<FieldError> recusas) =>
        Result.ValidationFailure([.. recusas, new FieldError(null, MotivoDeDecisaoHandlerErros.NaoEncontrado())]);

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            // As rotas exigem chave de idempotência: deixar a exceção escapar prenderia a reserva da
            // chave até o TTL. Descartar evita que o SaveChanges seguinte repita o mesmo UPDATE.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(MotivoDeDecisaoHandlerErros.SituacaoAlteradaConcorrentemente());
        }
    }
}
