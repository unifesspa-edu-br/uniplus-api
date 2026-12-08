namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarReferenciaReservaDemograficaCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarReferenciaReservaDemograficaCommand command,
        IReferenciaReservaDemograficaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result conferenciaDaDeclaracao = ReferenciaReservaDemografica.ValidarCamposDoPayload(command.CensoReferencia, command.PpiPercentual, command.QuilombolaPercentual, command.PcdPercentual, command.BaseLegal);

        ReferenciaReservaDemografica? referencia = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (referencia is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(conferenciaDaDeclaracao.Errors, new DomainError(
                ReferenciaReservaDemograficaErrorCodes.NaoEncontrada, "Referência de reserva demográfica não encontrada."));
        }

        return await AtualizarExistenteAsync(command, referencia, conferenciaDaDeclaracao.Errors, repository, unitOfWork, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        AtualizarReferenciaReservaDemograficaCommand command, ReferenciaReservaDemografica referencia,
        IReadOnlyList<FieldError> erros, IReferenciaReservaDemograficaRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result censo = erros.Any(e => e.Field == "censoReferencia")
            ? Result.Success()
            : await CensoUnicoDaReferencia.ConferirNaEdicaoAsync(referencia, command.CensoReferencia, repository, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. erros, .. censo.Errors];
        return recusas.Length > 0
            ? Result.ValidationFailure(recusas)
            : await AplicarEGravarAsync(referencia, command, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AplicarEGravarAsync(
        ReferenciaReservaDemografica referencia,
        AtualizarReferenciaReservaDemograficaCommand command,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result atualizada = referencia.Atualizar(
            command.CensoReferencia, command.PpiPercentual, command.QuilombolaPercentual, command.PcdPercentual, command.BaseLegal);

        return atualizada.IsFailure
            ? atualizada
            : await CensoUnicoDaReferencia.GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
