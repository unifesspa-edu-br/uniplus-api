namespace Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Wolverine.Attributes;

public static class ObterResultadoPreliminarDaChamadaQueryHandler
{
    [NonTransactional]
    public static Task<Result<ConferenciaDoResultadoPreliminarDto>> Handle(
        ObterResultadoPreliminarDaChamadaQuery query, ConferenciaDoResultadoPreliminar conferencia, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(conferencia);
        return conferencia.ObterAsync(query, cancellationToken);
    }
}
