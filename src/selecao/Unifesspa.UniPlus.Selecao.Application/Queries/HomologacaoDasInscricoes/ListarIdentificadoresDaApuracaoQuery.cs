namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed record ListarIdentificadoresDaApuracaoQuery(Guid ProcessoSeletivoId, Guid FaseId, Guid BancaId,
    AtoAutorizadoDaBanca Ato, SugestaoPedida Sugestao, string? NumeroDaInscricao, PedidoDaPaginaDaApuracao Pagina)
    : IQuery<Result<ListarIdentificadoresDaApuracaoResult>>
{
    internal PedidoDaApuracaoPaginada ParaPedido() => new(ProcessoSeletivoId, FaseId, BancaId, Ato, Sugestao, NumeroDaInscricao, Pagina);
}

public sealed record ListarIdentificadoresDaApuracaoResult(IReadOnlyList<IdentificadorDaInscricaoDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int Total, Guid VersaoRegenteId, int Ciclo);
