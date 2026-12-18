namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ListarTurmasDeIngressoQuery(Guid OfertaId) : IQuery<Result<IReadOnlyList<TurmaDeIngressoDto>>>;
public sealed record ObterTurmaDeIngressoQuery(Guid OfertaId, Guid TurmaId) : IQuery<Result<TurmaDeIngressoDto>>;
