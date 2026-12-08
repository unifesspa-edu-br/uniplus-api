namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="MarcarVigenteCalendarioDiasUteisCommand"/>: localiza o
/// vigente anterior (se houver) e o desmarca antes de marcar o novo — a invariante
/// "no máximo um vigente" é aplicada aqui (cross-agregado), reforçada pela
/// exclusion constraint de banco como defesa de última linha.
/// </summary>
public static class MarcarVigenteCalendarioDiasUteisCommandHandler
{
    public static async Task<Result> Handle(
        MarcarVigenteCalendarioDiasUteisCommand command,
        ICalendarioDiasUteisRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        CalendarioDiasUteis? calendario = await repository
            .ObterPorIdAsync(command.Id, cancellationToken)
            .ConfigureAwait(false);
        if (calendario is null)
        {
            return Result.Failure(new DomainError(
                CalendarioDiasUteisErrorCodes.NaoEncontrado,
                "Calendário de dias úteis não encontrado."));
        }

        Result marcarResult = calendario.MarcarVigente();
        if (marcarResult.IsFailure)
        {
            return marcarResult;
        }

        CalendarioDiasUteis? vigenteAnterior = await repository
            .ObterVigenteAsync(cancellationToken)
            .ConfigureAwait(false);
        if (vigenteAnterior is not null && vigenteAnterior.Id != calendario.Id)
        {
            vigenteAnterior.MarcarNaoVigente();
        }

        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

            // A exclusion constraint de vigência é DEFERRABLE INITIALLY DEFERRED — sem
            // forçar a checagem aqui, ela só rodaria no commit externo que o outbox do
            // Wolverine executa DEPOIS deste handler retornar (UseEntityFrameworkCoreTransactions
            // + AutoApplyTransactions, ADR-0004), fora do alcance deste catch.
            await unitOfWork.ForcarChecagemImediataDeConstraintsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ExclusionConstraintViolation.IsVigenteConflict(ex))
        {
            // A constraint aborta a transação; a recusa faz o responsável pelo pedido desfazer as alterações.
            return Result.Failure(new DomainError(
                CalendarioDiasUteisErrorCodes.ConflitoDeConcorrencia,
                "Outra alteração concorrente já marcou um calendário como vigente. Tente novamente."));
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            // Descarta o rastreamento para o outbox não tentar gravar novamente a alteração concorrente.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(
                CalendarioDiasUteisErrorCodes.ConflitoDeConcorrencia,
                "Este calendário foi modificado concorrentemente (possivelmente removido). Tente novamente."));
        }

        return Result.Success();
    }
}
