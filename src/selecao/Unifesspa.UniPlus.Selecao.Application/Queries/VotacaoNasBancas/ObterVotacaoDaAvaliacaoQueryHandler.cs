namespace Unifesspa.UniPlus.Selecao.Application.Queries.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Wolverine.Attributes;

public static class ObterVotacaoDaAvaliacaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<VotacaoDaAvaliacaoDto>> Handle(
        ObterVotacaoDaAvaliacaoQuery query, ConsultaDaVotacao consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ConsultarAsync(
            new(query.ProcessoSeletivoId, query.AtoAutorizado, query.AvaliacaoId), cancellationToken);
    }
}
