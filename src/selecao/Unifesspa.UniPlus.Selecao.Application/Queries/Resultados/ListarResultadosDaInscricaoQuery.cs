namespace Unifesspa.UniPlus.Selecao.Application.Queries.Resultados;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;

/// <summary>Os resultados publicados da classificação, vistos pela inscrição do dono do token.</summary>
public sealed record ListarResultadosDaInscricaoQuery(Guid ProcessoSeletivoId) : IQuery<Result<IReadOnlyList<ResultadoDaInscricaoDto>>>;
