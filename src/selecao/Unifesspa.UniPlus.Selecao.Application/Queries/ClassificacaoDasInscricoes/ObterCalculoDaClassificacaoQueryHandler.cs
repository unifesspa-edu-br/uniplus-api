namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

using Wolverine.Attributes;

public static class ObterCalculoDaClassificacaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<DetalheDoCalculoDaClassificacaoDto>> Handle(ObterCalculoDaClassificacaoQuery query, ConsultaDosCalculosDaClassificacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.DetalharAsync(query, cancellationToken);
    }
}
