namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public static class ListarConvocadosDaPropostaQueryHandler
{
    [NonTransactional]
    public static Task<Result<ConvocadosDaPropostaDto>> Handle(
        ListarConvocadosDaPropostaQuery query, ConsultaDosConvocadosDaProposta consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(
            new PedidoDaProposta(query.ProcessoSeletivoId, query.FaseId, query.Numero), query.OfertaCursoId, cancellationToken);
    }
}
