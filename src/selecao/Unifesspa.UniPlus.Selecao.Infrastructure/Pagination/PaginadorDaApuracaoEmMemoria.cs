namespace Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed class PaginadorDaApuracaoEmMemoria : IPaginadorDaApuracao
{
    public PaginaDaApuracao Paginar(ConjuntoApurado conjunto, PedidoDaPaginaDaApuracao pedido, IReadOnlyList<string?> forma)
    {
        ArgumentNullException.ThrowIfNull(conjunto);
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(forma);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pedido.Limit, nameof(pedido));
        CondicoesDoFiltro condicoes = CondicoesDoFiltro.De([.. forma.Select(ParteDoFiltro.De)]);
        if (pedido.AfterId is not null) condicoes.ConferirChave(pedido.AfterSortKey);
        LinhaApurada[] itens = Selecionar(conjunto, pedido);
        string chave = condicoes.EmitirChave();
        return new(Array.AsReadOnly(itens), PontoAnterior(conjunto, itens, chave), PontoProximo(conjunto, itens, chave), conjunto.Total);
    }

    private static LinhaApurada[] Selecionar(ConjuntoApurado conjunto, PedidoDaPaginaDaApuracao pedido)
    {
        IEnumerable<LinhaApurada> itens = conjunto.Itens;
        if (pedido.AfterId is Guid id)
            itens = itens.Where(linha => pedido.Direction == PaginationDirection.Next
                ? linha.InscricaoId.CompareTo(id) > 0 : linha.InscricaoId.CompareTo(id) < 0);
        return pedido.Direction == PaginationDirection.Prev
            ? [.. itens.TakeLast(pedido.Limit)] : [.. itens.Take(pedido.Limit)];
    }

    private static (string, Guid)? PontoAnterior(ConjuntoApurado conjunto, LinhaApurada[] itens, string chave) =>
        itens.Length > 0 && conjunto.Itens.Any(linha => linha.InscricaoId.CompareTo(itens[0].InscricaoId) < 0)
            ? (chave, itens[0].InscricaoId) : null;

    private static (string, Guid)? PontoProximo(ConjuntoApurado conjunto, LinhaApurada[] itens, string chave) =>
        itens.Length > 0 && conjunto.Itens.Any(linha => linha.InscricaoId.CompareTo(itens[^1].InscricaoId) > 0)
            ? (chave, itens[^1].InscricaoId) : null;
}
