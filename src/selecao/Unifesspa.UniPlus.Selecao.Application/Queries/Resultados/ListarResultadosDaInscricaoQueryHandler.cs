namespace Unifesspa.UniPlus.Selecao.Application.Queries.Resultados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Os resultados publicados da classificação, vistos pela inscrição do dono do token.</summary>
public static class ListarResultadosDaInscricaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<ResultadoDaInscricaoDto>>> Handle(
        ListarResultadosDaInscricaoQuery query,
        InscricaoDoDono inscricaoDoDono,
        ListaDosResultadosDaInscricao lista,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(inscricaoDoDono);
        ArgumentNullException.ThrowIfNull(lista);
        Result<Inscricao> inscricao = await inscricaoDoDono
            .ObterAtivaAsync(query.ProcessoSeletivoId, "consultar os resultados", cancellationToken).ConfigureAwait(false);

        return inscricao.IsFailure
            ? Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Failure(inscricao.Error!)
            : await lista.ListarAsync(inscricao.Value!, cancellationToken).ConfigureAwait(false);
    }
}
