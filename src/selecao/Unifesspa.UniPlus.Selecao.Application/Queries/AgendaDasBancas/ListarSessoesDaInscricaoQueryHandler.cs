namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Wolverine.Attributes;

public static class ListarSessoesDaInscricaoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<IReadOnlyList<SessaoDaInscricaoDto>>> Handle(ListarSessoesDaInscricaoQuery query, InscricaoDoDono inscricoes,
        SessoesDaPessoaConvocada sessoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(inscricoes);
        ArgumentNullException.ThrowIfNull(sessoes);
        Result<Guid> inscricaoId = await inscricoes.ObterIdDaAtivaAsync(
            query.ProcessoSeletivoId, "consultar as próprias sessões", cancellationToken).ConfigureAwait(false);
        return inscricaoId.IsSuccess
            ? Result<IReadOnlyList<SessaoDaInscricaoDto>>.Success(
                await sessoes.ListarAsync(query.ProcessoSeletivoId, inscricaoId.Value, cancellationToken).ConfigureAwait(false))
            : Result<IReadOnlyList<SessaoDaInscricaoDto>>.Failure(inscricaoId.Error!);
    }
}
