namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record InscricaoAindaSemLinhaDoEnemDto(
    Guid InscricaoId, string? NumeroDeInscricao, string? NomeDoCandidato, string? CpfMascarado,
    IReadOnlyList<OfertaEscolhidaDto>? Ofertas);
