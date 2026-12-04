namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Termos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A versão vigente do Termo de Confidencialidade e Responsabilidade, que a tela mostra a quem vai pedir.</summary>
public sealed record ObterTermoDeConfidencialidadeVigenteQuery : IQuery<Result<VersaoDoTermoDto>>;

/// <summary>Uma versão do termo pelo id: a fixada no pedido, que a tela de aceite mostra ao beneficiário.</summary>
public sealed record ObterVersaoDoTermoDeConfidencialidadeQuery(Guid Id) : IQuery<Result<VersaoDoTermoDto>>;

/// <summary>O histórico das versões, paginado por cursor opaco bidirecional (ADR-0026 + ADR-0089).</summary>
public sealed record ListarVersoesDoTermoDeConfidencialidadeQuery(string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction)
    : IQuery<Result<ListarVersoesDoTermoDeConfidencialidadeResult>>;

/// <summary>Resultado paginado: as âncoras são o número da versão e o <c>Id</c> de fronteira da página.</summary>
public sealed record ListarVersoesDoTermoDeConfidencialidadeResult(
    IReadOnlyList<VersaoDoTermoResumoDto> Items,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo);
