namespace Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Wolverine.Attributes;

public static class ListarConvocacoesDaAnaliseQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDeConvocacoesDaAnalise>> Handle(
        ListarConvocacoesDaAnaliseQuery query, ConsultaDasConvocacoesDaAnalise consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
