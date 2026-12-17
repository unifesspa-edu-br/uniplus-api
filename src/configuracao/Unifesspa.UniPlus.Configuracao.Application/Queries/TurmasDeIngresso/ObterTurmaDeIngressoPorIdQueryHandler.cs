namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterTurmaDeIngressoPorIdQueryHandler
{
    public static async Task<Result<TurmaDeIngressoDto>> Handle(
        ObterTurmaDeIngressoPorIdQuery query, IOfertaCursoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);

        if (await repository.ObterPorIdParaLeituraAsync(query.OfertaCursoId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result<TurmaDeIngressoDto>.Failure(RecusasDaOfertaCurso.NaoEncontrada());
        }

        TurmaDeIngresso? turma = await repository.ObterTurmaDeIngressoAsync(query.OfertaCursoId, query.TurmaId, cancellationToken).ConfigureAwait(false);

        return turma is null
            ? Result<TurmaDeIngressoDto>.Failure(OfertaCurso.TurmaNaoEncontrada().Error)
            : Result<TurmaDeIngressoDto>.Success(turma.ToDto());
    }
}
