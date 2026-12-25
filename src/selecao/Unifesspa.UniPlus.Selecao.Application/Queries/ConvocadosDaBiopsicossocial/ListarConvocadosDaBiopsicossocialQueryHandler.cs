namespace Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Wolverine.Attributes;

public static class ListarConvocadosDaBiopsicossocialQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDeConvocadosDaBiopsicossocial>> Handle(ListarConvocadosDaBiopsicossocialQuery query,
        ConsultaDosConvocadosDaBiopsicossocial consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
