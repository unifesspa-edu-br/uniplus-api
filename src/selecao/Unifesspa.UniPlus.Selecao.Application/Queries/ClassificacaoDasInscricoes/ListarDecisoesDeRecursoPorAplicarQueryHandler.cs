namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Wolverine.Attributes;

public static class ListarDecisoesDeRecursoPorAplicarQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDeDecisoesDeRecursoPorAplicar>> Handle(
        ListarDecisoesDeRecursoPorAplicarQuery query, ConsultaDasDecisoesPorAplicar consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
