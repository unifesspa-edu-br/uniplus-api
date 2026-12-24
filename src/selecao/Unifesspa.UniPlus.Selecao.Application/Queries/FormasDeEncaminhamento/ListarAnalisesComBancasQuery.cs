namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>As análises da fase e das etapas dela em que a unidade define o modo de distribuição das pessoas entre as bancas.</summary>
public sealed record ListarAnalisesComBancasQuery(Guid ProcessoId, Guid FaseId) : IQuery<Result<AnalisesComBancasDto>>;
