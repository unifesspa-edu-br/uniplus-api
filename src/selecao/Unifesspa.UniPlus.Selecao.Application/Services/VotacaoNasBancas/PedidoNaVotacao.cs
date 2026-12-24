namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>A avaliação de que o pedido trata, na banca em que o acesso foi decidido.</summary>
internal sealed record PedidoNaVotacao(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId);
