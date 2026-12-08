namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>Pedido de uma página de rascunhos acessíveis à pessoa.</summary>
public sealed record ListarRascunhosDeProcessosSeletivosQuery(
    string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction) : IQuery<ListarRascunhosDeProcessosSeletivosResult>;
