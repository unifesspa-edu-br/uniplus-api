namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>Lista os julgamentos de recurso encaminhados à banca, paginados por cursor (ADR-0026, ADR-0089).</summary>
public sealed record ListarJulgamentosDeRecursoDaBancaQuery(
    Guid ProcessoSeletivoId,
    Guid BancaId,
    string? AfterSortKey,
    Guid? AfterId,
    int Limit,
    PaginationDirection Direction) : IQuery<ListarJulgamentosDeRecursoDaBancaResult>;

/// <summary>Resultado da <see cref="ListarJulgamentosDeRecursoDaBancaQuery"/>.</summary>
public sealed record ListarJulgamentosDeRecursoDaBancaResult(
    IReadOnlyList<JulgamentoDeRecursoDaBancaDto> Items,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo);
