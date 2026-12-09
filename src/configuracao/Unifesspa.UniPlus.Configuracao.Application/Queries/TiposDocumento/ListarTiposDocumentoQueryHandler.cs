namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TiposDocumento;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarTiposDocumentoQueryHandler
{
    public static async Task<Result<ListarTiposDocumentoResult>> Handle(
        ListarTiposDocumentoQuery query, ITipoDocumentoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        Result<TermoDeBusca?> busca = TermoDeBusca.Criar(query.Busca);
        string? categoria = string.IsNullOrEmpty(query.Categoria) ? null : query.Categoria;
        List<FieldError> recusas = Recusas(busca, categoria);
        if (recusas.Count > 0)
        {
            return Result<ListarTiposDocumentoResult>.ValidationFailure(recusas);
        }

        return await ListarPaginaAsync(query, repository, busca.Value, categoria, cancellationToken).ConfigureAwait(false);
    }

    private static List<FieldError> Recusas(Result<TermoDeBusca?> busca, string? categoria)
    {
        List<FieldError> recusas = [];
        if (busca.IsFailure)
        {
            recusas.Add(new FieldError("q", busca.Error!));
        }

        if (categoria is not null && TipoDocumento.ConferirFormatoDaCategoria(categoria) is { } recusa)
        {
            recusas.Add(new FieldError("categoria", recusa));
        }

        return recusas;
    }

    private static async Task<Result<ListarTiposDocumentoResult>> ListarPaginaAsync(
        ListarTiposDocumentoQuery query, ITipoDocumentoRepository repository, TermoDeBusca? busca,
        string? categoria, CancellationToken cancellationToken)
    {
        (IReadOnlyList<TipoDocumento> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository
            .ListarPaginadoAsync(busca, categoria, query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken)
            .ConfigureAwait(false);
        TipoDocumentoDto[] items = [.. itens.Select(t => t.ToDto())];
        return Result<ListarTiposDocumentoResult>.Success(new ListarTiposDocumentoResult(items, anterior, proximo));
    }
}
