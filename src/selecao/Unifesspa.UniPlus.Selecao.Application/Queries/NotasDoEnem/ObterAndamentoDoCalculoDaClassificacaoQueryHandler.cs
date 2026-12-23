namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Wolverine.Attributes;

public static class ObterAndamentoDoCalculoDaClassificacaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<AndamentoDoCalculoDaClassificacaoDto>> Handle(
        ObterAndamentoDoCalculoDaClassificacaoQuery query, ConsultaDoAndamentoDoCalculo consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query, cancellationToken);
    }
}
