namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed record PedidoDaPaginaDaApuracao(Guid? AfterId, string? AfterSortKey, int Limit, PaginationDirection Direction);

public sealed record PaginaDaApuracao(IReadOnlyList<LinhaApurada> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int Total);

public interface IPaginadorDaApuracao
{
    PaginaDaApuracao Paginar(ConjuntoApurado conjunto, PedidoDaPaginaDaApuracao pedido, IReadOnlyList<string?> forma);
}
