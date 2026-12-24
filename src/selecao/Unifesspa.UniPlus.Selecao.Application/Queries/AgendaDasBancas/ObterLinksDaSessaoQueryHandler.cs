namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Wolverine.Attributes;

public static class ObterLinksDaSessaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<LinksDaSessaoDto>> Handle(
        ObterLinksDaSessaoQuery query, AberturaDosLinksDaSessao abertura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(abertura);
        return abertura.AbrirAsync(query.Acesso, query.SessaoId, cancellationToken);
    }
}
