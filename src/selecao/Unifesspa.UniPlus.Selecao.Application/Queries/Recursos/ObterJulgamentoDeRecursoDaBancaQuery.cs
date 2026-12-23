namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Consulta um julgamento de recurso encaminhado à banca do ato já autorizado.</summary>
public sealed record ObterJulgamentoDeRecursoDaBancaQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid JulgamentoId)
    : IQuery<Result<JulgamentoDeRecursoParaABancaDto>>;
