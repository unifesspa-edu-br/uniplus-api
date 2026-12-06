namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

public static class ListarModelosDeDocumentoQueryHandler
{
    public static async Task<ListarModelosDeDocumentoResult> Handle(ListarModelosDeDocumentoQuery query,
        IModeloDeDocumentoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        (IReadOnlyList<ModeloDeDocumento> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository.ListarPaginadoAsync(query.Filtro, query.AfterSortKey,
            query.AfterId, query.Limit, query.Direction, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, TipoDocumento> tipos = await repository.ObterTiposAsync(
            [.. itens.Select(m => m.TipoDeDocumentoId).Distinct()], cancellationToken).ConfigureAwait(false);
        return new([.. itens.Select(m => m.ToDto(tipos[m.TipoDeDocumentoId]))], anterior, proximo);
    }
}
