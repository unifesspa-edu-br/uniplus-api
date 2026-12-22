namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public static class ObterChamadaQueryHandler
{
    [NonTransactional]
    public static Task<Result<ChamadaDetalhadaDto>> Handle(
        ObterChamadaQuery query, ConsultaDasChamadas consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query.ProcessoSeletivoId, query.FaseId, query.ChamadaId, cancellationToken);
    }
}
