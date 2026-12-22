namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A página pedida das convocações de uma chamada da fase.</summary>
public sealed record ListarConvocacoesDaChamadaQuery(
    Guid ProcessoSeletivoId,
    Guid FaseId,
    Guid ChamadaId,
    string? AfterSortKey,
    Guid? AfterId,
    int Limit,
    PaginationDirection Direction) : IQuery<Result<PaginaDeConvocacoesDto>>;
