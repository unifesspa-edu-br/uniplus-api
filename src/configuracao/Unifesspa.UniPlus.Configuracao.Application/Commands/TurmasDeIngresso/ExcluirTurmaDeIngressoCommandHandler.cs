namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ExcluirTurmaDeIngressoCommandHandler
{
    public static async Task<Result> Handle(ExcluirTurmaDeIngressoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        OfertaCurso? oferta = await repository.ObterParaMutacaoAsync(command.OfertaId, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
            return Result.Failure(new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."));
        TurmaDeIngresso? turma = oferta.TurmasDeIngresso.FirstOrDefault(t => t.Id == command.TurmaId);
        Result resultado = oferta.ExcluirTurma(command.TurmaId);
        if (resultado.IsSuccess)
        {
            repository.ExcluirTurma(turma!);
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        return resultado;
    }
}
