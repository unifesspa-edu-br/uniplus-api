namespace Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Wolverine.Attributes;

public static class ListarChamadasDaBiopsicossocialQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ChamadasDaBiopsicossocialDto>> Handle(ListarChamadasDaBiopsicossocialQuery query,
        AcessoAosConvocadosDaBiopsicossocial acesso, ChamadasDaBiopsicossocial chamadas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(chamadas);
        Result<DecisaoPermitida> decisao = await acesso.DecidirAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result<ChamadasDaBiopsicossocialDto>.Failure(decisao.Error!);
        IReadOnlyList<ChamadaDaBiopsicossocial> doProcesso = await chamadas
            .DoProcessoAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return Result<ChamadasDaBiopsicossocialDto>.Success(
            new([.. doProcesso.Select(static chamada => new ChamadaDaConvocacaoDto(chamada.Id, chamada.Numero))]));
    }
}
