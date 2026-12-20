namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services;

public static class ListarConflitosDoRetornoDoInepQueryHandler
{
    public static Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> Handle(
        ListarConflitosDoRetornoDoInepQuery query, ConsultaDosConflitosDoInep consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ConsultarAsync(query, null, cancellationToken);
    }
}
