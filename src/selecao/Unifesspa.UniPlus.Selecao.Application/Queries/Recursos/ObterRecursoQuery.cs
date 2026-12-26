namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>A última versão do recurso apresentado pelo dono do token no prazo.</summary>
public sealed record ObterRecursoQuery(Guid ProcessoSeletivoId, Guid PrazoId) : IQuery<Result<RecursoDto>>;
