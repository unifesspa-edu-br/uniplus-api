namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed record ListarModelosDeDocumentoQuery(FiltroDosModelosDeDocumento Filtro, string? AfterSortKey,
    Guid? AfterId, int Limit, PaginationDirection Direction) : IQuery<ListarModelosDeDocumentoResult>;

public sealed record ListarModelosDeDocumentoResult(IReadOnlyList<ModeloDeDocumentoDoCadastroDto> Items,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
