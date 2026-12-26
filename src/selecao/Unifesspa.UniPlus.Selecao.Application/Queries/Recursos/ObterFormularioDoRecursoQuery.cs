namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>O formulário do recurso para quem pode recorrer do resultado.</summary>
public sealed record ObterFormularioDoRecursoQuery(Guid ProcessoSeletivoId, Guid PrazoId) : IQuery<Result<FormularioDoRecursoDto>>;
