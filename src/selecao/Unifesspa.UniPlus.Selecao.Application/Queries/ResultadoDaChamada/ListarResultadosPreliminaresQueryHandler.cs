namespace Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Wolverine.Attributes;

public static class ListarResultadosPreliminaresQueryHandler
{
    [NonTransactional]
    public static Task<Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>> Handle(
        ListarResultadosPreliminaresQuery query, ConsultaDosResultadosPreliminares consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query.ProcessoSeletivoId, cancellationToken);
    }
}
