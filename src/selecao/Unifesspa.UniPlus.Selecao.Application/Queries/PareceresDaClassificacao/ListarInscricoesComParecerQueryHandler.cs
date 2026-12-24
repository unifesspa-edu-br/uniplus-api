namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Wolverine.Attributes;

public static class ListarInscricoesComParecerQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDaConsulta<InscricaoComParecerDto>>> Handle(
        ListarInscricoesComParecerQuery query, IConsultaDosPareceresDaClassificacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query.Pedido, cancellationToken);
    }
}
