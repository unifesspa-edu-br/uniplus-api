namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Obtém uma turma de ingresso pela oferta e pelo identificador da turma.</summary>
public sealed record ObterTurmaDeIngressoPorIdQuery(Guid OfertaCursoId, Guid TurmaId) : IQuery<Result<TurmaDeIngressoDto>>;
