namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Lista as turmas de ingresso da oferta, sem paginação, em ordem de ano de ingresso e número.</summary>
public sealed record ListarTurmasDeIngressoQuery(Guid OfertaCursoId) : IQuery<Result<IReadOnlyList<TurmaDeIngressoDto>>>;
