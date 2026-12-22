namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

using Wolverine.Attributes;

public static class ListarPendenciasDoCalculoQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDePendenciasDoCalculo>> Handle(
        ListarPendenciasDoCalculoQuery query, ConsultaDasPendenciasDoCalculo consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
