namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class PareceresDaClassificacaoRepository(UniPlusDbContext context) : IPareceresDaClassificacaoRepository
{
    public async Task<IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao>> ObterVigentesAsync(
        OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        IQueryable<ParecerDaClassificacao> vigentes = NaoSubstituidos(ocorrencia).Where(p => inscricaoIds.Contains(p.InscricaoId));
        List<ParecerDaClassificacao> pareceres = await vigentes.Include(static p => p.ItensDescumpridos)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid CalculoId, Guid InscricaoId), InscricaoNoCalculo> avaliadas = await AvaliadasNos(vigentes)
            .ToDictionaryAsync(static i => (i.CalculoId, i.InscricaoId), cancellationToken).ConfigureAwait(false);
        return pareceres.ToDictionary(static p => p.InscricaoId, p => new ParecerVigenteDaClassificacao(p, avaliadas[(p.CalculoId, p.InscricaoId)]));
    }

    public async Task<IReadOnlyDictionary<Guid, InscricaoNoCalculo>> ListarAvaliadasAsync(
        OcorrenciaDoItemDoEdital ocorrencia, Guid? inscricaoId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        IQueryable<InscricaoNoCalculo> avaliadas = AvaliadasNos(NaoSubstituidos(ocorrencia));
        if (inscricaoId is { } pedida) avaliadas = avaliadas.Where(i => i.InscricaoId == pedida);
        return await avaliadas.ToDictionaryAsync(static i => i.InscricaoId, cancellationToken).ConfigureAwait(false);
    }

    public void Adicionar(ParecerDaClassificacao parecer)
    {
        ArgumentNullException.ThrowIfNull(parecer);
        context.PareceresDaClassificacao.Add(parecer);
    }

    private IQueryable<InscricaoNoCalculo> AvaliadasNos(IQueryable<ParecerDaClassificacao> pareceres) => context.InscricoesNoCalculo.AsNoTracking()
        .Where(i => pareceres.Any(p => p.CalculoId == i.CalculoId && p.InscricaoId == i.InscricaoId));

    private IQueryable<ParecerDaClassificacao> NaoSubstituidos(OcorrenciaDoItemDoEdital ocorrencia)
    {
        DbSet<ParecerDaClassificacao> pareceres = context.PareceresDaClassificacao;
        return pareceres.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == ocorrencia.ProcessoSeletivoId
                && p.ItemDoEdital == ocorrencia.ItemDoEdital && p.CicloDoItem == ocorrencia.CicloDoItem
                && !pareceres.Any(outro => outro.SubstituiId == p.Id));
    }
}
