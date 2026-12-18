namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

internal sealed record PedidoDaApuracaoPaginada(Guid ProcessoSeletivoId, Guid FaseId, Guid BancaId,
    AtoAutorizadoDaBanca Ato, SugestaoPedida Sugestao, string? NumeroDaInscricao, PedidoDaPaginaDaApuracao Pagina);
