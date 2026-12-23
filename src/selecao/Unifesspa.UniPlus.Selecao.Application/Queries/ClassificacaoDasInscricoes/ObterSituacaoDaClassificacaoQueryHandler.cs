namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

using Wolverine.Attributes;

public static class ObterSituacaoDaClassificacaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<SituacaoDaClassificacaoDoItemDto>> Handle(ObterSituacaoDaClassificacaoQuery query, ConsultaDaSituacaoDoCalculo consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query, cancellationToken);
    }
}
