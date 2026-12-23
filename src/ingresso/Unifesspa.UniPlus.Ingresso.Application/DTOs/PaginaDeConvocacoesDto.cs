namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

/// <summary>A página a entregar, com os pontos de onde continuar para cada lado.</summary>
public sealed record PaginaDeConvocacoesDto(
    IReadOnlyList<ConvocacaoDaChamadaDto> Itens,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo);
