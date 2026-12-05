namespace Unifesspa.UniPlus.Configuracao.Application.Commands.PesosAreaEnem;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Remove o quadro de pesos. O processo seletivo guarda o código e uma cópia dos
/// pesos, sem depender da identidade do quadro; por isso, seu uso não impede a remoção.
/// </summary>
public static class RemoverPesoAreaEnemCommandHandler
{
    public static async Task<Result> Handle(
        RemoverPesoAreaEnemCommand command,
        IPesoAreaEnemRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        PesoAreaEnem? peso = await repository
            .ObterPorIdAsync(command.Id, cancellationToken)
            .ConfigureAwait(false);
        if (peso is null)
        {
            return Result.Failure(new DomainError(
                PesoAreaEnemErrorCodes.NaoEncontrado,
                "Linha de pesos do ENEM não encontrada."));
        }

        repository.Remover(peso);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
