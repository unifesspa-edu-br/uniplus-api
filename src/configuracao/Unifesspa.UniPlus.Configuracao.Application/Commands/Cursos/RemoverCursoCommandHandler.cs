namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Cursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="RemoverCursoCommand"/>. Soft-delete via
/// <c>SoftDeleteInterceptor</c> — bloqueia quando o curso é referenciado por
/// oferta de curso viva.
/// </summary>
public static class RemoverCursoCommandHandler
{
    public static async Task<Result> Handle(
        RemoverCursoCommand command,
        ICursoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Curso? curso = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (curso is null)
        {
            return Result.Failure(new DomainError(
                CursoErrorCodes.NaoEncontrado,
                "Curso não encontrado."));
        }

        if (await repository.ReferenciadoPorOfertaCursoVivaAsync(command.Id, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(new DomainError(
                CursoErrorCodes.RemocaoBloqueadaPorOfertaCurso,
                "Não é possível remover um Curso referenciado por oferta de curso ativa."));
        }

        repository.Remover(curso);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
