namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ListasDeConferencia;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ObterListaDeConferenciaQuery(Guid Id) : IQuery<Result<ListaDeConferenciaDto>>;
public sealed record ListarListasDeConferenciaQuery(string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction, bool? Ativo) : IQuery<ListarListasDeConferenciaResult>;
public sealed record ListarListasDeConferenciaResult(IReadOnlyList<ListaDeConferenciaDto> Items, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);

public static class ObterListaDeConferenciaQueryHandler
{
    public static async Task<Result<ListaDeConferenciaDto>> Handle(ObterListaDeConferenciaQuery query, IListaDeConferenciaRepository repository, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ListaDeConferencia? lista = await repository.ObterPorIdParaLeituraAsync(query.Id, ct).ConfigureAwait(false);
        return lista is null ? Result<ListaDeConferenciaDto>.Failure(new DomainError(ListaDeConferenciaErrorCodes.NaoEncontrada, "Lista de conferência não encontrada."))
            : Result<ListaDeConferenciaDto>.Success(lista.ToDto());
    }
}

public static class ListarListasDeConferenciaQueryHandler
{
    public static async Task<ListarListasDeConferenciaResult> Handle(ListarListasDeConferenciaQuery query, IListaDeConferenciaRepository repository, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        (IReadOnlyList<ListaDeConferencia> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository.ListarPaginadoAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, query.Ativo, ct).ConfigureAwait(false);
        return new([.. itens.Select(static lista => lista.ToDto())], anterior, proximo);
    }
}
