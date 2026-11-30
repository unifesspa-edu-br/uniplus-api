namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Lista todos os dados do catálogo <c>dados_do_candidato</c> (ADR-0111), ordenados
/// por código. O vocabulário é fechado e de baixo volume (nove dados), portanto a
/// leitura não é paginada.
/// </summary>
public sealed record ListarDadosCandidatoQuery : IQuery<ListarDadosCandidatoResult>;
