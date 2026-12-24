namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Wolverine.Attributes;

public static class ListarPessoasDoCalculoQueryHandler
{
    [NonTransactional]
    public static Task<Result<PaginaDasPessoasDoCalculo>> Handle(
        ListarPessoasDoCalculoQuery query, ConsultaDasPessoasDoCalculo consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
