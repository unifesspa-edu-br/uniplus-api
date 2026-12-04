namespace Unifesspa.UniPlus.Configuracao.Application.Commands.BaseLegalDoFada;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class RemoverBaseLegalDoFadaCommandHandler
{
    public static async Task<Result> Handle(
        RemoverBaseLegalDoFadaCommand command,
        IBaseLegalDoFadaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ConferirArgumentos(command, repository, unitOfWork);
        BaseLegalDoFada? entity = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        return entity is null
            ? Result.Failure(RecusasDaBaseLegalDoFada.NaoEncontrada())
            : await RemoverAsync(entity, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static void ConferirArgumentos(
        RemoverBaseLegalDoFadaCommand command, IBaseLegalDoFadaRepository repository, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
    }

    private static async Task<Result> RemoverAsync(
        BaseLegalDoFada entity,
        IBaseLegalDoFadaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        repository.Remover(entity);

        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
