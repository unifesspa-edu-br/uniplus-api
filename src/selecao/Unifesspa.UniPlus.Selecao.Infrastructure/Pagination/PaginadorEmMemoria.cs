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

    public PaginaEmMemoria<TLinha> PaginarNaOrdem<TLinha>(
        IReadOnlyList<TLinha> linhasEmOrdem, Func<TLinha, bool> aparece, PedidoDaPaginaEmMemoria pedido, IReadOnlyList<string?> forma)
        where TLinha : ILinhaDaInscricao
    {
        ArgumentNullException.ThrowIfNull(linhasEmOrdem);
        ArgumentNullException.ThrowIfNull(aparece);
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(forma);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pedido.Limit, nameof(pedido));
        CondicoesDoFiltro condicoes = CondicoesDoFiltro.De([.. forma.Select(ParteDoFiltro.De)]);
        if (pedido.AfterId is not null) condicoes.ConferirChave(pedido.AfterSortKey);
        int[] visiveis = [.. Enumerable.Range(0, linhasEmOrdem.Count).Where(posicao => aparece(linhasEmOrdem[posicao]))];
        Range trecho = Trecho(visiveis, PosicaoDaContinuacao(linhasEmOrdem, pedido.AfterId), pedido);
        TLinha[] itens = [.. visiveis[trecho].Select(posicao => linhasEmOrdem[posicao])];
        string chave = condicoes.EmitirChave();
        return new(Array.AsReadOnly(itens), itens.Length > 0 && trecho.Start.Value > 0 ? (chave, itens[0].InscricaoId) : null,
            itens.Length > 0 && trecho.End.Value < visiveis.Length ? (chave, itens[^1].InscricaoId) : null, visiveis.Length);
    }

    private static int? PosicaoDaContinuacao<TLinha>(IReadOnlyList<TLinha> linhasEmOrdem, Guid? inscricaoId)
        where TLinha : ILinhaDaInscricao
    {
        if (inscricaoId is not { } id) return null;
        for (int posicao = 0; posicao < linhasEmOrdem.Count; posicao++)
        {
            if (linhasEmOrdem[posicao].InscricaoId == id) return posicao;
        }
        throw new CursorAnchorMismatchException();
    }

    private static Range Trecho(int[] visiveis, int? continuacao, PedidoDaPaginaEmMemoria pedido)
    {
        if (pedido.Direction == PaginationDirection.Prev)
        {
            int fim = visiveis.Count(posicao => continuacao is null || posicao < continuacao);
            return Math.Max(0, fim - pedido.Limit)..fim;
        }
        int restantes = visiveis.Count(posicao => continuacao is null || posicao > continuacao);
        int inicio = visiveis.Length - restantes;
        return inicio..(inicio + Math.Min(pedido.Limit, restantes));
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
