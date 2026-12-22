namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>
/// Lista as confirmações de interesse de uma chamada, na ordem em que chegaram, paginadas por cursor bidirecional
/// (ADR-0026, ADR-0089).
/// </summary>
public sealed record ListarManifestacoesDaChamadaQuery(
    Guid ProcessoSeletivoId,
    Guid FaseId,
    int NumeroDaChamada,
    string? AfterSortKey,
    Guid? AfterId,
    int Limit,
    PaginationDirection Direction) : IQuery<Result<ManifestacoesDaChamada>>;

/// <summary>Uma página das confirmações da chamada.</summary>
public sealed record ManifestacoesDaChamada(
    IReadOnlyList<ManifestacaoDaChamadaDto> Itens,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo);
