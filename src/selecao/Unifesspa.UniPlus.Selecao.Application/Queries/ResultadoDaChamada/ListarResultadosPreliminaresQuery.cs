namespace Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;

/// <summary>Os resultados preliminares por chamada das fases em que a pessoa pode publicar (`GET .../resultados-preliminares`).</summary>
public sealed record ListarResultadosPreliminaresQuery(Guid ProcessoSeletivoId) : IQuery<Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>>;
