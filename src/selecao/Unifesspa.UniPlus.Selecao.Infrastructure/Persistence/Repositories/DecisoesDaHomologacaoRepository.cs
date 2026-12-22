namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class DecisoesDaHomologacaoRepository(UniPlusDbContext context) : IDecisoesDaHomologacaoRepository
{
    public async Task<IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao>> ObterVigentesAsync(
        OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        DbSet<DecisaoDaHomologacaoDaInscricao> decisoes = context.DecisoesDaHomologacao;
        return await decisoes.AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == ocorrencia.ProcessoSeletivoId
                && d.ItemDoEdital == ocorrencia.ItemDoEdital && d.CicloDoItem == ocorrencia.CicloDoItem
                && inscricaoIds.Contains(d.InscricaoId)
                && !decisoes.Any(o => o.SubstituiId == d.Id))
            .Select(d => new { d.InscricaoId, Decisao = new DecisaoVigenteDaInscricao(d.Id, d.Resultado, d.MotivoId, d.TextoComplementar, d.DecididoEm) })
            .ToDictionaryAsync(d => d.InscricaoId, d => d.Decisao, cancellationToken).ConfigureAwait(false);
    }

    public void Adicionar(DecisaoDaHomologacaoDaInscricao decisao)
    {
        ArgumentNullException.ThrowIfNull(decisao);
        context.DecisoesDaHomologacao.Add(decisao);
    }
}
