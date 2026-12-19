namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Wolverine.Attributes;

public static class ListarIdentificadoresDaApuracaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>>> Handle(
        ListarIdentificadoresDaApuracaoQuery query, ConsultaDaApuracaoDaHomologacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarIdentificadoresAsync(query, cancellationToken);
    }
}
