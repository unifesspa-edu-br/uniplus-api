namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class PareceresDaClassificacaoRepository(UniPlusDbContext context) : IPareceresDaClassificacaoRepository
{
    public async Task<IReadOnlyDictionary<Guid, ParecerVigente>> ObterVigentesAsync(
        OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        IQueryable<ParecerDaClassificacao> vigentes = NaoSubstituidos(ocorrencia, inscricaoIds);
        List<ParecerDaClassificacao> pareceres = await vigentes.Include(static p => p.ItensDescumpridos)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid CalculoId, Guid InscricaoId), InscricaoNoCalculo> avaliadas = await context.InscricoesNoCalculo.AsNoTracking()
            .Where(i => vigentes.Any(p => p.CalculoId == i.CalculoId && p.InscricaoId == i.InscricaoId))
            .ToDictionaryAsync(static i => (i.CalculoId, i.InscricaoId), cancellationToken).ConfigureAwait(false);
        return pareceres.ToDictionary(static p => p.InscricaoId, p => new ParecerVigente(p, avaliadas[(p.CalculoId, p.InscricaoId)]));
    }

    public void Adicionar(ParecerDaClassificacao parecer)
    {
        ArgumentNullException.ThrowIfNull(parecer);
        context.PareceresDaClassificacao.Add(parecer);
    }

    private IQueryable<ParecerDaClassificacao> NaoSubstituidos(OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds)
    {
        DbSet<ParecerDaClassificacao> pareceres = context.PareceresDaClassificacao;
        return pareceres.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == ocorrencia.ProcessoSeletivoId
                && p.ItemDoEdital == ocorrencia.ItemDoEdital && p.CicloDoItem == ocorrencia.CicloDoItem
                && inscricaoIds.Contains(p.InscricaoId)
                && !pareceres.Any(outro => outro.SubstituiId == p.Id));
    }
}
