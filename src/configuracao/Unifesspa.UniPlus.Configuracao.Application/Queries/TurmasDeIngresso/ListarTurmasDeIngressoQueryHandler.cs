namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarTurmasDeIngressoQueryHandler
{
    public static async Task<Result<IReadOnlyList<TurmaDeIngressoDto>>> Handle(
        ListarTurmasDeIngressoQuery query, IOfertaCursoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);

        if (await repository.ObterPorIdParaLeituraAsync(query.OfertaCursoId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result<IReadOnlyList<TurmaDeIngressoDto>>.Failure(RecusasDaOfertaCurso.NaoEncontrada());
        }

        IReadOnlyList<Domain.Entities.TurmaDeIngresso> turmas = await repository
            .ListarTurmasDeIngressoAsync(query.OfertaCursoId, cancellationToken)
            .ConfigureAwait(false);

        return Result<IReadOnlyList<TurmaDeIngressoDto>>.Success([.. turmas.Select(static turma => turma.ToDto())]);
    }
}
