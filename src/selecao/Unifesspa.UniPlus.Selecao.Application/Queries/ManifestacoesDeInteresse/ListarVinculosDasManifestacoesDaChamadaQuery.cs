namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>Consulta os vínculos das confirmações de uma chamada.</summary>
public sealed record ListarVinculosDasManifestacoesDaChamadaQuery(
    Guid ProcessoSeletivoId, Guid FaseId, int NumeroDaChamada, string? AfterSortKey, Guid? AfterId,
    int Limit, PaginationDirection Direction) : IQuery<Result<VinculosDasManifestacoesDaChamada>>;

/// <summary>Uma página dos vínculos das confirmações.</summary>
public sealed record VinculosDasManifestacoesDaChamada(
    IReadOnlyList<VinculoDaManifestacaoDto> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
