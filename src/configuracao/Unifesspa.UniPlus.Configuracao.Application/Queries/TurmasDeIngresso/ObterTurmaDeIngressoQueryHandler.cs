namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterTurmaDeIngressoQueryHandler
{
    public static async Task<Result<TurmaDeIngressoDto>> Handle(ObterTurmaDeIngressoQuery query, IOfertaCursoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        OfertaCurso? oferta = await repository.ObterComTurmasParaLeituraAsync(query.OfertaId, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
            return Result<TurmaDeIngressoDto>.Failure(new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."));
        TurmaDeIngresso? turma = oferta.TurmasDeIngresso.FirstOrDefault(t => t.Id == query.TurmaId);
        return turma is null
            ? Result<TurmaDeIngressoDto>.Failure(new DomainError(TurmaDeIngressoErrorCodes.NaoEncontrada, "Turma de ingresso não encontrada."))
            : Result<TurmaDeIngressoDto>.Success(TurmaDeIngressoDto.De(turma));
    }
}
