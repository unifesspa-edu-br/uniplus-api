namespace Unifesspa.UniPlus.Selecao.Application.Queries.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>A votação de um cadastro, como quem consulta pode vê-la.</summary>
public sealed record ObterVotacaoDaAvaliacaoQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId)
    : IQuery<Result<VotacaoDaAvaliacaoDto>>;
