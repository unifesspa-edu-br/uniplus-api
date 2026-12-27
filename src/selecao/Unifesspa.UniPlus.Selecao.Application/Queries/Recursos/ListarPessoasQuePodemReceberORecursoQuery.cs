namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Lista a quem o recurso de um julgamento da banca do ato já autorizado pode ser passado.</summary>
public sealed record ListarPessoasQuePodemReceberORecursoQuery(
    Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid JulgamentoId)
    : IQuery<Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>>;
