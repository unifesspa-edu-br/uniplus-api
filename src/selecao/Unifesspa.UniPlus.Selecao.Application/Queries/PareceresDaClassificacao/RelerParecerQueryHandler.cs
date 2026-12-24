namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Wolverine.Attributes;

public static class RelerParecerQueryHandler
{
    [NonTransactional]
    public static Task<Result<ParecerRelidoDto>> Handle(
        RelerParecerQuery query, IReleituraDoParecer releitura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(releitura);
        return releitura.RelerAsync(query.Pedido, cancellationToken);
    }
}
