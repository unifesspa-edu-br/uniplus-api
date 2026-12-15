namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record ListarInscricoesAindaSemLinhaResult(
    IReadOnlyList<InscricaoAindaSemLinhaDoEnemDto> Items,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int? Total);

public sealed record InscricaoAindaSemLinhaDoEnemDto(
    Guid InscricaoId, string? NumeroDeInscricao, string? NomeDoCandidato, string? CpfMascarado,
    IReadOnlyList<OfertaEscolhidaDto>? Ofertas);
