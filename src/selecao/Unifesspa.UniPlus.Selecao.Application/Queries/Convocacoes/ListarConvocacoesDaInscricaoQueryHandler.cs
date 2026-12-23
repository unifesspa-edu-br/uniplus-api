namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarConvocacoesDaInscricaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>> Handle(
        ListarConvocacoesDaInscricaoQuery query,
        AcessoAConvocacao acesso,
        ResumosDasConvocacoes resumos,
        IUserContext userContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(resumos);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Result<ConvocacoesDaPessoa> daPessoa = await acesso
            .ListarAsync(query.ProcessoSeletivoId, userContext, "ler as convocações", cancellationToken).ConfigureAwait(false);
        return daPessoa.IsFailure
            ? Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Failure(daPessoa.Error!)
            : Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Success(
                await resumos.LerAsync(daPessoa.Value!, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false));
    }
}
