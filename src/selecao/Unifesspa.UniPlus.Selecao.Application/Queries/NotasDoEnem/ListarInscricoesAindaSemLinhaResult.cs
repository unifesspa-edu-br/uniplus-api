namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

public sealed record ListarInscricoesAindaSemLinhaResult(
    IReadOnlyList<InscricaoDoProcessoDto> Items,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int? Total);
