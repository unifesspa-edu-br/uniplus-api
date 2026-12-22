namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O formulário do recurso para quem pode recorrer do resultado.</summary>
public static class ObterFormularioDoRecursoQueryHandler
{
    public static async Task<Result<FormularioDoRecursoDto>> Handle(
        ObterFormularioDoRecursoQuery query,
        InscricaoDoDono inscricaoDoDono,
        FormularioParaRecorrer formulario,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(inscricaoDoDono);
        ArgumentNullException.ThrowIfNull(formulario);
        Result<Inscricao> inscricao = await inscricaoDoDono
            .ObterAtivaAsync(query.ProcessoSeletivoId, "consultar o formulário do recurso", cancellationToken).ConfigureAwait(false);

        return inscricao.IsFailure
            ? Result<FormularioDoRecursoDto>.Failure(inscricao.Error!)
            : await formulario.ObterAsync(inscricao.Value!, query.PrazoId, cancellationToken).ConfigureAwait(false);
    }
}
