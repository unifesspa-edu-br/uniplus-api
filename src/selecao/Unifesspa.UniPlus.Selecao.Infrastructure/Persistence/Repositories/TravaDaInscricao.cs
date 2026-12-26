namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Trava a linha da inscrição com o mesmo limite de espera da linha do processo.</summary>
internal sealed class TravaDaInscricao(UniPlusDbContext context, IOptions<TravaDoProcessoOptions> opcoes) : ITravaDaInscricao
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(context, opcoes.Value);

    public Task TravarAsync(Guid inscricaoId, CancellationToken cancellationToken = default) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.InscricaoExclusivaQueAceitaLinhasFilhas, inscricaoId, cancellationToken);
}
