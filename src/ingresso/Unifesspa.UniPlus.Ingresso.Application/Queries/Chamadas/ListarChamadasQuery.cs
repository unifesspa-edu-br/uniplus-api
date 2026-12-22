namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As chamadas publicadas de uma fase.</summary>
public sealed record ListarChamadasQuery(Guid ProcessoSeletivoId, Guid FaseId) : IQuery<Result<IReadOnlyList<ChamadaDto>>>;
