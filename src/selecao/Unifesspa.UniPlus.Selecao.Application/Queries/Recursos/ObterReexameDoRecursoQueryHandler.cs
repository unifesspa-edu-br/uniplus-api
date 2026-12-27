namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Wolverine.Attributes;

public static class ObterReexameDoRecursoQueryHandler
{
    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e a transação seguraria a conexão até o registro do acesso ser confirmado.
    /// </summary>
    [NonTransactional]
    public static Task<Result<ReexameAbertoDto>> Handle(
        ObterReexameDoRecursoQuery query, AberturaDoReexame abertura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(abertura);

        return abertura.AbrirAsync(query, cancellationToken);
    }
}
