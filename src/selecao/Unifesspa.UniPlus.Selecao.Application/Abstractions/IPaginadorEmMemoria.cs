namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Pagination;

public sealed record PedidoDaPaginaEmMemoria(Guid? AfterId, string? AfterSortKey, int Limit, PaginationDirection Direction);

public sealed record PaginaEmMemoria<TLinha>(IReadOnlyList<TLinha> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int Total);

/// <summary>Uma linha por inscrição, numa listagem que o sistema calcula inteira antes de separar em páginas.</summary>
public interface ILinhaDaInscricao
{
    Guid InscricaoId { get; }
}

public interface IPaginadorEmMemoria
{
    /// <param name="linhas">Em ordem crescente do identificador da inscrição, sem repetição.</param>
    /// <param name="forma">O que a listagem usou para se formar; mudando, a continuação de uma página anterior é recusada.</param>
    PaginaEmMemoria<TLinha> Paginar<TLinha>(IReadOnlyList<TLinha> linhas, PedidoDaPaginaEmMemoria pedido, IReadOnlyList<string?> forma)
        where TLinha : ILinhaDaInscricao;
}
