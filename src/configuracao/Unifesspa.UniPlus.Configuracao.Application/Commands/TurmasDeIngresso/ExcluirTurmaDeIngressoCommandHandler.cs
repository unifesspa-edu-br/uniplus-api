namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="ExcluirTurmaDeIngressoCommand"/>: a exclusão é física e não confere regra contra as outras turmas.
/// Carrega a oferta pela mesma trava, para a exclusão não se intercalar com um cadastro que lê as turmas da oferta.
/// </summary>
public static class ExcluirTurmaDeIngressoCommandHandler
{
    public static async Task<Result> Handle(
        ExcluirTurmaDeIngressoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        OfertaCurso? oferta = await repository.ObterComTurmasParaAlterarAsync(command.OfertaCursoId, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
        {
            return Result.Failure(RecusasDaOfertaCurso.NaoEncontrada());
        }

        return await ExcluirAsync(oferta, command.TurmaId, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ExcluirAsync(
        OfertaCurso oferta, Guid turmaId, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        TurmaDeIngresso? turma = oferta.TurmasDeIngresso.FirstOrDefault(candidata => candidata.Id == turmaId);
        Result excluida = oferta.ExcluirTurmaDeIngresso(turmaId);
        if (excluida.IsFailure)
        {
            return excluida;
        }

        repository.RemoverTurmaDeIngresso(turma!);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
