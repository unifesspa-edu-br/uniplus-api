namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record PedidoDaApuracaoPaginada(Guid ProcessoSeletivoId, Guid FaseId, Guid BancaId,
    AtoAutorizadoDaBanca Ato, FiltroDaApuracao Filtro, PedidoDaPaginaDaApuracao Pagina);
