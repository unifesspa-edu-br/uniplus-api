namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

public sealed record ListarInscricoesAindaSemLinhaResult(
    IReadOnlyList<InscricaoAindaSemLinhaDoEnemDto> Items,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int? Total);
