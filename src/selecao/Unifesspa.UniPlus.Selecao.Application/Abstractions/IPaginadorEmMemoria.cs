namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Pagination;

public sealed record PedidoDaPaginaEmMemoria(Guid? AfterId, string? AfterSortKey, int Limit, PaginationDirection Direction);

public sealed record PaginaEmMemoria<TLinha>(IReadOnlyList<TLinha> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int Total);

/// <summary>Uma linha com identificador próprio, numa listagem que o sistema calcula inteira antes de separar em páginas.</summary>
public interface ILinhaIdentificada
{
    /// <summary>O identificador que ordena a lista e marca onde a página seguinte continua.</summary>
    Guid IdDaLinha { get; }
}

/// <summary>Uma linha por inscrição, identificada por ela.</summary>
public interface ILinhaDaInscricao : ILinhaIdentificada
{
    Guid InscricaoId { get; }

    Guid ILinhaIdentificada.IdDaLinha => InscricaoId;
}

public interface IPaginadorEmMemoria
{
    /// <param name="linhas">Em ordem crescente do identificador da linha, sem repetição.</param>
    /// <param name="forma">O que a listagem usou para se formar; mudando, a continuação de uma página anterior é recusada.</param>
    PaginaEmMemoria<TLinha> Paginar<TLinha>(IReadOnlyList<TLinha> linhas, PedidoDaPaginaEmMemoria pedido, IReadOnlyList<string?> forma)
        where TLinha : ILinhaIdentificada;

    /// <summary>
    /// Separa em páginas uma lista que tem ordem própria. A continuação é a posição da inscrição na lista completa: se ela deixar de
    /// aparecer entre uma página e outra, ninguém se repete nem se perde.
    /// </summary>
    /// <param name="linhasEmOrdem">A lista completa, inclusive o que o filtro esconde, na ordem da resposta e sem repetir inscrição.</param>
    /// <param name="aparece">O filtro. O total e os pontos de continuação contam só as linhas que passam nele.</param>
    /// <param name="forma">Como em <see cref="Paginar"/>; inclui o que define a ordem e o filtro.</param>
    /// <remarks>A continuação de uma inscrição que não está na lista completa é recusada, como a de outra consulta.</remarks>
    PaginaEmMemoria<TLinha> PaginarNaOrdem<TLinha>(
        IReadOnlyList<TLinha> linhasEmOrdem, Func<TLinha, bool> aparece, PedidoDaPaginaEmMemoria pedido, IReadOnlyList<string?> forma)
        where TLinha : ILinhaDaInscricao;
}
