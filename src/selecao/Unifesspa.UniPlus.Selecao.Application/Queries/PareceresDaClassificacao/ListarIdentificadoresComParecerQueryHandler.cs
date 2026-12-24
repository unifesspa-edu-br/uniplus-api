namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Wolverine.Attributes;

public static class ListarIdentificadoresComParecerQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto>>> Handle(
        ListarIdentificadoresComParecerQuery query, IConsultaDosPareceresDaClassificacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarIdentificadoresAsync(query.Pedido, cancellationToken);
    }
}
