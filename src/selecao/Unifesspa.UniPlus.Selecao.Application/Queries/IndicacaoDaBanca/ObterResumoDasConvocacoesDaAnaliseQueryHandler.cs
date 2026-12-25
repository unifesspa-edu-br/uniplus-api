namespace Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Wolverine.Attributes;

public static class ObterResumoDasConvocacoesDaAnaliseQueryHandler
{
    [NonTransactional]
    public static Task<Result<ResumoDasConvocacoesDaAnaliseDto>> Handle(
        ObterResumoDasConvocacoesDaAnaliseQuery query, ConsultaDasConvocacoesDaAnalise consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ResumirAsync(query, cancellationToken);
    }
}
