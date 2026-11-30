namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;

/// <summary>
/// Resultado da <see cref="ListarDadosCandidatoQuery"/>: o vocabulário fechado de dados do candidato, cada
/// dado com os operadores que uma condição pode usar sobre ele. Não vaza a entidade de domínio.
/// </summary>
public sealed record ListarDadosCandidatoResult(IReadOnlyList<DadoDoCatalogoDto> Itens);
