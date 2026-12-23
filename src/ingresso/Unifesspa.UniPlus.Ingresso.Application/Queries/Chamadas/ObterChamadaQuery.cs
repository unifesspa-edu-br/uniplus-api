namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Uma chamada da fase, com os adiamentos.</summary>
public sealed record ObterChamadaQuery(Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId) : IQuery<Result<ChamadaDetalhadaDto>>;
