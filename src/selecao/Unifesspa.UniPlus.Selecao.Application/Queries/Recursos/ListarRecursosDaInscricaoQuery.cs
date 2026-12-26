namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>Os prazos de recurso que dizem respeito à inscrição do dono do token.</summary>
public sealed record ListarRecursosDaInscricaoQuery(Guid ProcessoSeletivoId) : IQuery<Result<IReadOnlyList<RecursoDaInscricaoDto>>>;
