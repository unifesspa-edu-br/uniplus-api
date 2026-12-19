namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Wolverine.Attributes;

public static class ConsultarApuracaoDaHomologacaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> Handle(
        ConsultarApuracaoDaHomologacaoQuery query, ConsultaDaApuracaoDaHomologacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ConsultarAsync(query, cancellationToken);
    }
}
