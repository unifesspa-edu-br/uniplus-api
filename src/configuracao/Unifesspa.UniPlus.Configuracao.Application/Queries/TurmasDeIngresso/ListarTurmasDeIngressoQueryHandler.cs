namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarTurmasDeIngressoQueryHandler
{
    public static async Task<Result<IReadOnlyList<TurmaDeIngressoDto>>> Handle(ListarTurmasDeIngressoQuery query, IOfertaCursoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        OfertaCurso? oferta = await repository.ObterComTurmasParaLeituraAsync(query.OfertaId, cancellationToken).ConfigureAwait(false);
        return oferta is null
            ? Result<IReadOnlyList<TurmaDeIngressoDto>>.Failure(new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."))
            : Result<IReadOnlyList<TurmaDeIngressoDto>>.Success([.. oferta.TurmasDeIngresso.OrderBy(t => t.AnoDeIngresso).ThenBy(t => t.Numero).Select(TurmaDeIngressoDto.De)]);
    }
}
