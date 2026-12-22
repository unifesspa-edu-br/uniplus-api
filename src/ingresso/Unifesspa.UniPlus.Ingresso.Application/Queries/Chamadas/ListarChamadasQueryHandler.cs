namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public static class ListarChamadasQueryHandler
{
    [NonTransactional]
    public static Task<Result<IReadOnlyList<ChamadaDto>>> Handle(
        ListarChamadasQuery query, ConsultaDasChamadas consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query.ProcessoSeletivoId, query.FaseId, cancellationToken);
    }
}
