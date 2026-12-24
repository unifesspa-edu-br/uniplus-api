namespace Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Conta os votos e encerra a votação de um cadastro, a pedido de quem conduz a banca.</summary>
public sealed record EncerrarVotacaoCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    int NumeroDaVotacao) : ICommand<Result<EncerramentoDaVotacaoDto>>;
