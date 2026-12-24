namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Wolverine.Attributes;

public static class ObterPessoaDoCalculoQueryHandler
{
    [NonTransactional]
    public static Task<Result<DetalheDaPessoaDoCalculoDto>> Handle(
        ObterPessoaDoCalculoQuery query, ConsultaDasPessoasDoCalculo consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query, cancellationToken);
    }
}
