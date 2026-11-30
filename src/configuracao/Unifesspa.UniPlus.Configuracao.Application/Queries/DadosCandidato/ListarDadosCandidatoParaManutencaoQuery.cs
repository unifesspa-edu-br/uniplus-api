namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Lista de manutenção do catálogo de dados, paginada, com filtro opcional pela origem (token
/// canônico) e pelo estado ativo.
/// </summary>
public sealed record ListarDadosCandidatoParaManutencaoQuery(
    string? AfterSortKey,
    Guid? AfterId, int Limit, PaginationDirection Direction, string? Origem, bool? Ativo)
    : IQuery<Result<ListarDadosCandidatoParaManutencaoResult>>;
