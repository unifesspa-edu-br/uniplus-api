namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public interface IDecisaoDaHomologacaoDasInscricoes
{
    internal Task<Result<ReciboDasDecisoesDto>> DecidirAsync(PedidoDaDecisao pedido, AtoAutorizadoDaBanca ato,
        Guid processoId, DateTimeOffset instante, CancellationToken ct);
}
