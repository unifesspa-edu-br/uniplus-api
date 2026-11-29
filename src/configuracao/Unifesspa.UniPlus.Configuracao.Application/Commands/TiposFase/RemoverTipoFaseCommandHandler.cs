namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposFase;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="RemoverTipoFaseCommand"/>. Soft-delete via
/// <c>SoftDeleteInterceptor</c>. Nunca bloqueado por referência: o único consumo
/// da fase é por snapshot-copy desacoplado no Módulo Seleção (ADR-0061), que não
/// impede a remoção lógica; e não há FK intra-banco apontando para a fase.
/// </summary>
public static class RemoverTipoFaseCommandHandler
{
    public static async Task<Result> Handle(
        RemoverTipoFaseCommand command,
        ITipoFaseRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        TipoFase? fase = await repository
            .ObterPorIdAsync(command.Id, cancellationToken)
            .ConfigureAwait(false);
        if (fase is null)
        {
            return TipoDeFaseNaoEncontrado();
        }

        return await RemoverDoCatalogoAsync(fase, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverDoCatalogoAsync(
        TipoFase fase, ITipoFaseRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        repository.Remover(fase);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static Result TipoDeFaseNaoEncontrado() => Result.Failure(new DomainError(
        TipoFaseErrorCodes.NaoEncontrado,
        "Tipo de fase não encontrado."));
}
