namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>As versões enviadas do recurso, da primeira à que vale.</summary>
public sealed record ListarVersoesDoRecursoQuery(Guid ProcessoSeletivoId, Guid PrazoId) : IQuery<Result<IReadOnlyList<VersaoDoRecursoDto>>>;
