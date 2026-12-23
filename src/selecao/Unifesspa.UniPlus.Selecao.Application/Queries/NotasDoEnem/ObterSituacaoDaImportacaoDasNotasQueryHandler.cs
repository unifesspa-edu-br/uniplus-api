namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Wolverine.Attributes;

public static class ObterSituacaoDaImportacaoDasNotasQueryHandler
{
    [NonTransactional]
    public static Task<Result<SituacaoDaImportacaoDasNotasDto>> Handle(
        ObterSituacaoDaImportacaoDasNotasQuery query, ConsultaDaSituacaoDaImportacaoDasNotas consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query, cancellationToken);
    }
}
