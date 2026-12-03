namespace Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;

using Domain.Entities;

using DTOs;

using Kernel.Results;

using Services;
using Services.Inscricoes;


/// <summary>Avalia o preenchimento da tela depois de conferir o titular da inscrição ativa.</summary>
public static class AvaliarInscricaoQueryHandler
{
    public static async Task<Result<AvaliacaoDaInscricaoDto>> Handle(
        AvaliarInscricaoQuery query, InscricaoDoDono inscricoes,
        ConsultaDaAvaliacaoDaInscricao consulta, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(inscricoes);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(timeProvider);
        Result<Inscricao> acesso = await inscricoes.ObterAtivaAsync(query.ProcessoSeletivoId, "consultar a inscrição", cancellationToken).ConfigureAwait(false);
        return acesso.IsFailure
            ? Result<AvaliacaoDaInscricaoDto>.Failure(acesso.Error!)
            : await consulta.AvaliarAsync(acesso.Value!, query, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

}
