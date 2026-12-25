namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Todas as análises com bancas da fase e das etapas dela.</summary>
public sealed record ListarAnalisesComBancasQuery(Guid ProcessoId, Guid FaseId) : IQuery<Result<AnalisesComBancasDto>>;
