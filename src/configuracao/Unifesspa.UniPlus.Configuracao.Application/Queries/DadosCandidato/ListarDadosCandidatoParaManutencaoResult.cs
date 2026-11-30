namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;

public sealed record ListarDadosCandidatoParaManutencaoResult(
    IReadOnlyList<DadoDeManutencaoDto> Items, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
