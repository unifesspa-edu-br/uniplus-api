namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Wolverine.Attributes;

public static class ListarRecursosSemBancaQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDeRecursosSemBanca>> Handle(
        ListarRecursosSemBancaQuery query, ConsultaDosRecursosSemBanca consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
