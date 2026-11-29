namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TiposFase;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;

public static class ListarTiposFaseQueryHandler
{
    public static async Task<ListarTiposFaseResult> Handle(
        ListarTiposFaseQuery query,
        ITipoFaseRepository repository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);

        (IReadOnlyList<TipoFase> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository
            .ListarPaginadoAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken)
            .ConfigureAwait(false);

        TipoFaseDto[] items = [.. itens.Select(f => f.ToDto())];
        return new ListarTiposFaseResult(items, anterior, proximo);
    }
}
