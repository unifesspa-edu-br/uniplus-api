namespace Unifesspa.UniPlus.Configuracao.Domain.Interfaces;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Pagination;

public interface IListaDeConferenciaRepository
{
    Task<ListaDeConferencia?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ListaDeConferencia?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken);
    Task<(IReadOnlyList<ListaDeConferencia> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, bool? ativo, CancellationToken cancellationToken);
    Task AdicionarAsync(ListaDeConferencia lista, CancellationToken cancellationToken);
    Task<bool> CodigoExisteAsync(string codigo, CancellationToken cancellationToken);
}
