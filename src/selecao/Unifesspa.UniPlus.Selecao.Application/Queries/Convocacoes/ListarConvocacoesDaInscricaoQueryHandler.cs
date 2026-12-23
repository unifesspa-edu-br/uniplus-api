namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

public static class ListarConvocacoesDaInscricaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>> Handle(
        ListarConvocacoesDaInscricaoQuery query,
        AcessoAConvocacao acesso,
        ResumosDasConvocacoes resumos,
        IUserContext userContext,
        RelogioDoEnvio relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(resumos);
        ArgumentNullException.ThrowIfNull(relogio);

        Result<ConvocacoesDaPessoa> daPessoa = await acesso
            .ListarAsync(query.ProcessoSeletivoId, userContext, "ler as convocações", cancellationToken).ConfigureAwait(false);
        return daPessoa.IsFailure
            ? Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Failure(daPessoa.Error!)
            : await ResumirAsync(daPessoa.Value!, resumos, relogio, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>> ResumirAsync(ConvocacoesDaPessoa daPessoa,
        ResumosDasConvocacoes resumos, RelogioDoEnvio relogio, CancellationToken cancellationToken)
    {
        Result<EnvioDasRespostas> envio = relogio.Agora();
        return envio.IsFailure
            ? Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Failure(envio.Error!)
            : Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Success(
                await resumos.LerAsync(daPessoa, envio.Value!, cancellationToken).ConfigureAwait(false));
    }
}
