namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>A última versão do recurso apresentado pelo dono do token no prazo.</summary>
public static class ObterRecursoQueryHandler
{
    public static async Task<Result<RecursoDto>> Handle(
        ObterRecursoQuery query,
        ConsultaDoRecursoApresentado consulta,
        TimeProvider relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<RecursoLido> lido = await consulta.ObterAsync(query.ProcessoSeletivoId, query.PrazoId, cancellationToken).ConfigureAwait(false);

        return lido.IsFailure
            ? Result<RecursoDto>.Failure(lido.Error!)
            : Result<RecursoDto>.Success(ProjecaoDoRecurso.Atual(lido.Value!, relogio.GetUtcNow()));
    }
}
