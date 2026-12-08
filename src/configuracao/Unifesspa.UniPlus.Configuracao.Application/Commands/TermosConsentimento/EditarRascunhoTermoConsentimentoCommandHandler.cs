namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TermosConsentimento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class EditarRascunhoTermoConsentimentoCommandHandler
{
    public static async Task<Result> Handle(
        EditarRascunhoTermoConsentimentoCommand command,
        ITermoConsentimentoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result conferenciaDaDeclaracao = TermoConsentimento.ValidarCamposDoPayload(command.TextoRascunho, command.BaseLegalRascunho);

        TermoConsentimento? termo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (termo is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(conferenciaDaDeclaracao.Errors, new DomainError(
                TermoConsentimentoErrorCodes.NaoEncontrado, "Termo de consentimento não encontrado."));
        }

        return await EditarExistenteAsync(command, termo, conferenciaDaDeclaracao.Errors, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> EditarExistenteAsync(
        EditarRascunhoTermoConsentimentoCommand command,
        TermoConsentimento termo,
        IReadOnlyList<FieldError> recusas,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result editado = termo.EditarRascunho(command.TextoRascunho, command.BaseLegalRascunho);

        return editado.IsFailure
            ? editado
            : await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    /// <remarks>
    /// O xmin de TermoConsentimento (ver TermoConsentimentoConfiguration) guarda qualquer UPDATE concorrente, não só a
    /// promoção: duas edições simultâneas do mesmo rascunho colidem aqui. O rastreamento é descartado ANTES de devolver
    /// porque o outbox do Wolverine chama SaveChangesAsync de novo após o handler retornar (ADR-0004); sem isso a mesma
    /// exceção estouraria fora deste catch, virando 500 em vez de 409.
    /// </remarks>
    private static async Task<Result> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

            return Result.Success();
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();

            return Result.Failure(new DomainError(
                TermoConsentimentoErrorCodes.ConflitoDeConcorrencia,
                "O termo foi modificado concorrentemente. Recarregue e tente novamente."));
        }
    }
}
