namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Confirma a mudança nos documentos do recurso. O conflito é tratado aqui porque o pedido traz chave de idempotência: as alterações são
/// descartadas para que a gravação seguinte da mesma transação não repita a falha.
/// </summary>
internal static class GravacaoDosDocumentosDoRecurso
{
    /// <param name="recusas">As recusas do pedido; com alguma, nada é gravado.</param>
    /// <param name="unitOfWork">A unidade de trabalho do pedido.</param>
    /// <param name="cancellationToken">O cancelamento do pedido.</param>
    /// <returns>As recusas do pedido ou o conflito com outro; vazio quando gravou.</returns>
    public static async Task<IReadOnlyList<FieldError>> GravarAsync(
        IReadOnlyList<FieldError> recusas, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (recusas.Count > 0)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return recusas;
        }

        return await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<FieldError>> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return [];
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex) || EhOutroPedido(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return [new FieldError(null, new DomainError(
                RecursoErrorCodes.ConflitoDeConcorrencia, "Outro pedido mudou os documentos deste recurso ao mesmo tempo. Tente de novo."))];
        }
    }

    private static bool EhOutroPedido(Exception ex) => ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(ex)
        is IDocumentosDoRecurso.ChaveDaInscricaoNoPrazo or IDocumentosDoRecurso.ChaveDoDocumento;
}
