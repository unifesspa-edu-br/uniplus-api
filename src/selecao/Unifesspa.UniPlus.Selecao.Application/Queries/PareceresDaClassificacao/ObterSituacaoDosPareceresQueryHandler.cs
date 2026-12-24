namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Wolverine.Attributes;

public static class ObterSituacaoDosPareceresQueryHandler
{
    [NonTransactional]
    public static Task<Result<IReadOnlyList<SituacaoDosPareceresDto>>> Handle(
        ObterSituacaoDosPareceresQuery query, IConsultaDosPareceresDaClassificacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.SituarAsync(query.ProcessoSeletivoId, query.Ato, cancellationToken);
    }
}
