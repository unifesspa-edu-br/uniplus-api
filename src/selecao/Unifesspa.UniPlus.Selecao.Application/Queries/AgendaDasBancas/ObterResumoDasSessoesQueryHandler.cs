namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Wolverine.Attributes;

public static class ObterResumoDasSessoesQueryHandler
{
    [NonTransactional]
    public static Task<ResumoDasSessoesDto> Handle(ObterResumoDasSessoesQuery query, ResumoDasSessoes resumo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(resumo);
        return resumo.ResumirAsync(query.ProcessoSeletivoId, query.AtoAutorizado.Vinculos.BancaId, cancellationToken);
    }
}
