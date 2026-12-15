namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ListasDeConferencia;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ListarListasDeConferenciaAtivasQuery(string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction) : IQuery<ListarListasDeConferenciaResult>;
public sealed record ObterListaDeConferenciaAtivaQuery(Guid Id) : IQuery<Result<ListaDeConferenciaDto>>;

public static class ListarListasDeConferenciaAtivasQueryHandler
{
    public static async Task<ListarListasDeConferenciaResult> Handle(ListarListasDeConferenciaAtivasQuery query, IListaDeConferenciaRepository repository, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        (IReadOnlyList<ListaDeConferencia> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository.ListarPaginadoAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, true, ct).ConfigureAwait(false);
        return new([.. itens.Select(static lista => lista.ToDto())], anterior, proximo);
    }
}

public static class ObterListaDeConferenciaAtivaQueryHandler
{
    public static async Task<Result<ListaDeConferenciaDto>> Handle(ObterListaDeConferenciaAtivaQuery query, IListaDeConferenciaRepository repository, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ListaDeConferencia? lista = await repository.ObterPorIdParaLeituraAsync(query.Id, ct).ConfigureAwait(false);
        return lista is { Ativo: true } ? Result<ListaDeConferenciaDto>.Success(lista.ToDto())
            : Result<ListaDeConferenciaDto>.Failure(new DomainError(ListaDeConferenciaErrorCodes.NaoEncontrada, "Lista de conferência não encontrada."));
    }
}
