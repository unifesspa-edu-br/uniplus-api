namespace Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

public sealed class PaginadorEmMemoria : IPaginadorEmMemoria
{
    public PaginaEmMemoria<TLinha> Paginar<TLinha>(IReadOnlyList<TLinha> linhas, PedidoDaPaginaEmMemoria pedido, IReadOnlyList<string?> forma)
        where TLinha : ILinhaDaInscricao
    {
        ArgumentNullException.ThrowIfNull(linhas);
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(forma);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pedido.Limit, nameof(pedido));
        CondicoesDoFiltro condicoes = CondicoesDoFiltro.De([.. forma.Select(ParteDoFiltro.De)]);
        if (pedido.AfterId is not null) condicoes.ConferirChave(pedido.AfterSortKey);
        TLinha[] itens = Selecionar(linhas, pedido);
        string chave = condicoes.EmitirChave();
        return new(Array.AsReadOnly(itens), PontoAnterior(linhas, itens, chave), PontoProximo(linhas, itens, chave), linhas.Count);
    }

    private static TLinha[] Selecionar<TLinha>(IReadOnlyList<TLinha> linhas, PedidoDaPaginaEmMemoria pedido)
        where TLinha : ILinhaDaInscricao
    {
        IEnumerable<TLinha> itens = linhas;
        if (pedido.AfterId is Guid id)
            itens = itens.Where(linha => pedido.Direction == PaginationDirection.Next
                ? linha.InscricaoId.CompareTo(id) > 0 : linha.InscricaoId.CompareTo(id) < 0);
        return pedido.Direction == PaginationDirection.Prev
            ? [.. itens.TakeLast(pedido.Limit)] : [.. itens.Take(pedido.Limit)];
    }

    private static (string, Guid)? PontoAnterior<TLinha>(IReadOnlyList<TLinha> linhas, TLinha[] itens, string chave)
        where TLinha : ILinhaDaInscricao =>
        itens.Length > 0 && linhas.Any(linha => linha.InscricaoId.CompareTo(itens[0].InscricaoId) < 0)
            ? (chave, itens[0].InscricaoId) : null;

    private static (string, Guid)? PontoProximo<TLinha>(IReadOnlyList<TLinha> linhas, TLinha[] itens, string chave)
        where TLinha : ILinhaDaInscricao =>
        itens.Length > 0 && linhas.Any(linha => linha.InscricaoId.CompareTo(itens[^1].InscricaoId) > 0)
            ? (chave, itens[^1].InscricaoId) : null;
}
