namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using DTOs;

/// <summary>Página de rascunhos e pontos de continuação.</summary>
public sealed record ListarRascunhosDeProcessosSeletivosResult(
    IReadOnlyList<RascunhoDeProcessoSeletivoResumoDto> Items,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
