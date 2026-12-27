namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O texto, as respostas e os documentos dos recursos de um julgamento da banca do ato já autorizado.</summary>
public sealed record ObterConteudoDoRecursoDaBancaQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid JulgamentoId)
    : IQuery<Result<ConteudoDoRecursoParaABancaDto>>;
