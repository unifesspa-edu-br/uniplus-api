namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Os prazos de recurso que dizem respeito à inscrição do dono do token.</summary>
public static class ListarRecursosDaInscricaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<RecursoDaInscricaoDto>>> Handle(
        ListarRecursosDaInscricaoQuery query,
        InscricaoDoDono inscricaoDoDono,
        ListaDosRecursosDaInscricao lista,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(inscricaoDoDono);
        ArgumentNullException.ThrowIfNull(lista);
        Result<Inscricao> inscricao = await inscricaoDoDono
            .ObterAtivaAsync(query.ProcessoSeletivoId, "consultar os recursos", cancellationToken).ConfigureAwait(false);

        return inscricao.IsFailure
            ? Result<IReadOnlyList<RecursoDaInscricaoDto>>.Failure(inscricao.Error!)
            : await lista.ListarAsync(inscricao.Value!, cancellationToken).ConfigureAwait(false);
    }
}
