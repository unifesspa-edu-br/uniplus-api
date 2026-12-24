namespace Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Wolverine.Attributes;

public static class ListarPessoasDoResultadoPreliminarQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDePessoasDoResultadoDto>> Handle(
        ListarPessoasDoResultadoPreliminarQuery query, PessoasDoResultadoPreliminar pessoas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(pessoas);
        return pessoas.ListarAsync(query, cancellationToken);
    }
}
