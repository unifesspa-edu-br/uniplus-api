namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public static class ListarConvocacoesDaChamadaQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDeConvocacoesDto>> Handle(
        ListarConvocacoesDaChamadaQuery query, ConsultaDosConvocados consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
