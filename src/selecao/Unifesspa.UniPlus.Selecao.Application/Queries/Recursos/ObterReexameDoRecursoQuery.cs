namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O que a banca reexamina num recurso.</summary>
public sealed record ObterReexameDoRecursoQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid RecursoId)
    : IQuery<Result<ReexameAbertoDto>>;
