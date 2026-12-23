namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>As chamadas e as modalidades dos cadastros que a pessoa vê e quantos estão com ela.</summary>
public sealed record ObterResumoDosCadastrosQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado) : IQuery<Result<ResumoDosCadastrosDto>>;
