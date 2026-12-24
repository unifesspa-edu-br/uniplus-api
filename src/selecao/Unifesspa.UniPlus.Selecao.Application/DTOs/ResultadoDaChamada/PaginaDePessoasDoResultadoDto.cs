namespace Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>A página a entregar, com os pontos de onde continuar para cada lado.</summary>
public sealed record PaginaDePessoasDoResultadoDto(
    IReadOnlyList<PessoaDoResultadoPreliminarDto> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
