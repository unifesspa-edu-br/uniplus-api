namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>As versões enviadas do recurso, da primeira à que vale.</summary>
public static class ListarVersoesDoRecursoQueryHandler
{
    public static async Task<Result<IReadOnlyList<VersaoDoRecursoDto>>> Handle(
        ListarVersoesDoRecursoQuery query,
        ConsultaDoRecursoApresentado consulta,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        Result<RecursoLido> lido = await consulta.ObterAsync(query.ProcessoSeletivoId, query.PrazoId, cancellationToken).ConfigureAwait(false);

        return lido.IsFailure
            ? Result<IReadOnlyList<VersaoDoRecursoDto>>.Failure(lido.Error!)
            : Result<IReadOnlyList<VersaoDoRecursoDto>>.Success(ProjecaoDoRecurso.Versoes(lido.Value!.Recurso));
    }
}
