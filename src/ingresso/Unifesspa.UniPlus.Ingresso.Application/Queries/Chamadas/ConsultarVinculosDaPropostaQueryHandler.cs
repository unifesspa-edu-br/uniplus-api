namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public static class ConsultarVinculosDaPropostaQueryHandler
{
    // Espera outro sistema: a transação aberta seguraria uma conexão do banco durante a espera.
    [NonTransactional]
    public static Task<Result<VinculosDaPropostaDto>> Handle(
        ConsultarVinculosDaPropostaQuery query, ConsultaDosVinculosDaProposta consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ConsultarAsync(
            new PedidoDaProposta(query.ProcessoSeletivoId, query.FaseId, query.Numero), query.OfertaCursoId, cancellationToken);
    }
}
