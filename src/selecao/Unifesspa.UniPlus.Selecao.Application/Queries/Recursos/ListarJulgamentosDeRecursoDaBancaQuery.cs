namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Lista os julgamentos de recurso encaminhados à banca, paginados por cursor (ADR-0026, ADR-0089).</summary>
/// <param name="ProcessoSeletivoId">O processo seletivo.</param>
/// <param name="BancaId">A banca.</param>
/// <param name="Situacao">A situação escolhida; nula quando a lista não é filtrada.</param>
/// <param name="Pagina">A página pedida e se o total vem com ela.</param>
public sealed record ListarJulgamentosDeRecursoDaBancaQuery(
    Guid ProcessoSeletivoId,
    Guid BancaId,
    SituacaoDoJulgamento? Situacao,
    PaginaPedida Pagina) : IQuery<ListarJulgamentosDeRecursoDaBancaResult>;

/// <summary>Resultado da <see cref="ListarJulgamentosDeRecursoDaBancaQuery"/>.</summary>
public sealed record ListarJulgamentosDeRecursoDaBancaResult(
    IReadOnlyList<JulgamentoDeRecursoDaBancaDto> Items,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo,
    int? Total);
