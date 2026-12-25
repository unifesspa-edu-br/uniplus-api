namespace Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Wolverine.Attributes;

public static class ObterResumoDosConvocadosDaBiopsicossocialQueryHandler
{
    [NonTransactional]
    public static Task<Result<ResumoDosConvocadosDaBiopsicossocialDto>> Handle(ObterResumoDosConvocadosDaBiopsicossocialQuery query,
        ResumoDosConvocadosDaBiopsicossocial resumo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(resumo);
        return resumo.ResumirAsync(query.Chamada, cancellationToken);
    }
}
