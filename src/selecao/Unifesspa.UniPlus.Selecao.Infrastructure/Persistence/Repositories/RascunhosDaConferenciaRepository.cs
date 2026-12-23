namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Globalization;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

internal sealed class RascunhosDaConferenciaRepository(UniPlusDbContext contexto) : IRascunhosDaConferenciaRepository
{
    public async Task<RascunhoLido?> LerAsync(Guid atribuicaoId, CancellationToken cancellationToken)
    {
        var lido = await contexto.Set<RascunhoDaConferencia>().AsNoTracking()
            .Where(rascunho => rascunho.AtribuicaoId == atribuicaoId)
            .Select(static rascunho => new { Rascunho = rascunho, Versao = EF.Property<uint>(rascunho, "Version") })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return lido is null ? null : new(lido.Rascunho, Texto(lido.Versao));
    }

    public Task<RascunhoDaConferencia?> ObterParaGravarAsync(Guid atribuicaoId, CancellationToken cancellationToken) =>
        contexto.Set<RascunhoDaConferencia>().SingleOrDefaultAsync(rascunho => rascunho.AtribuicaoId == atribuicaoId, cancellationToken);

    public string VersaoDe(RascunhoDaConferencia rascunho)
    {
        ArgumentNullException.ThrowIfNull(rascunho);
        return Texto(contexto.Entry(rascunho).Property<uint>("Version").CurrentValue);
    }

    public void Adicionar(RascunhoDaConferencia rascunho) => contexto.Set<RascunhoDaConferencia>().Add(rascunho);

    public Task ApagarDaAvaliacaoAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        contexto.Set<RascunhoDaConferencia>().Where(rascunho => rascunho.AvaliacaoId == avaliacaoId)
            .ExecuteDeleteAsync(cancellationToken);

    private static string Texto(uint versao) => versao.ToString(CultureInfo.InvariantCulture);
}
