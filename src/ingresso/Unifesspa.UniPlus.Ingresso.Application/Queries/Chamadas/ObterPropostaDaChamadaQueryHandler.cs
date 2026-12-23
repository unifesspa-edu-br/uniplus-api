namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public static class ObterPropostaDaChamadaQueryHandler
{
    [NonTransactional]
    public static Task<Result<PropostaDaChamadaDto>> Handle(
        ObterPropostaDaChamadaQuery query, ConsultaDaProposta consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(new PedidoDaProposta(query.ProcessoSeletivoId, query.FaseId, query.Numero), cancellationToken);
    }
}
