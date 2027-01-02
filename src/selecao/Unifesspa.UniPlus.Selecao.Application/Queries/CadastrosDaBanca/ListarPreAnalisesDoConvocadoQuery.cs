namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>As pré-análises da pessoa convocada no cadastro, para quem conduz a banca de análise.</summary>
public sealed record ListarPreAnalisesDoConvocadoQuery(
    Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId)
    : IQuery<Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>>;
