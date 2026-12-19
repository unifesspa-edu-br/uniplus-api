namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed record ConsultarApuracaoDaHomologacaoQuery(Guid ProcessoSeletivoId, Guid FaseId, Guid BancaId,
    AtoAutorizadoDaBanca Ato, FiltroDaApuracao Filtro, PedidoDaPaginaDaApuracao Pagina)
    : IQuery<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>>
{
    internal PedidoDaApuracaoPaginada ParaPedido() => new(ProcessoSeletivoId, FaseId, BancaId, Ato, Filtro, Pagina);
}
