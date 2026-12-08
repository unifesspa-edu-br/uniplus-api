namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="CriarReferenciaReservaDemograficaCommand"/>: confere os campos e a unicidade do Censo aceito entre referências vivas,
/// reúne as recusas e grava quando não há impedimentos.
/// </summary>
public static class CriarReferenciaReservaDemograficaCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarReferenciaReservaDemograficaCommand command,
        IReferenciaReservaDemograficaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<ReferenciaReservaDemografica> referenciaResult = ReferenciaReservaDemografica.Criar(
            command.CensoReferencia, command.PpiPercentual, command.QuilombolaPercentual, command.PcdPercentual, command.BaseLegal);

        Result censo = referenciaResult.Errors.Any(e => e.Field == "censoReferencia")
            ? Result.Success()
            : await CensoUnicoDaReferencia.ConferirAsync(command.CensoReferencia!.Trim(), null, repository, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. referenciaResult.Errors, .. censo.Errors];
        return recusas.Length > 0
            ? Result<Guid>.ValidationFailure(recusas)
            : await IncluirAsync(referenciaResult.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> IncluirAsync(
        ReferenciaReservaDemografica referencia,
        IReferenciaReservaDemograficaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(referencia, cancellationToken).ConfigureAwait(false);
        Result gravado = await CensoUnicoDaReferencia.GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);

        return gravado.IsFailure
            ? Result<Guid>.ValidationFailure(gravado.Errors)
            : Result<Guid>.Success(referencia.Id);
    }
}
