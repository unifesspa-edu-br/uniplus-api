namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class ManifestacoesDeInteresseRepository(UniPlusDbContext context) : IManifestacoesDeInteresseRepository
{
    public Task<ManifestacaoDeInteresseRecebida?> ObterAsync(
        Guid inscricaoId, NumeroDaChamada numeroDaChamada, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(numeroDaChamada);
        return context.ManifestacoesDeInteresse.AsNoTracking()
            .SingleOrDefaultAsync(m => m.InscricaoId == inscricaoId && m.NumeroDaChamada == numeroDaChamada, cancellationToken);
    }

    public async Task<IReadOnlyList<ManifestacaoDeInteresseRecebida>> ListarDaInscricaoAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await context.ManifestacoesDeInteresse.AsNoTracking()
            .Where(m => m.InscricaoId == inscricaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ManifestacaoDeInteresseRecebida>> ListarDasInscricoesAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);
        if (inscricoes.Count == 0) return [];
        return await context.ManifestacoesDeInteresse.AsNoTracking()
            .Where(m => m.ProcessoSeletivoId == processoSeletivoId && inscricoes.Contains(m.InscricaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<ManifestacaoDeInteresseRecebida> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarDaChamadaAsync(
        Guid processoSeletivoId, NumeroDaChamada numeroDaChamada, string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(numeroDaChamada);
        // A inscrição cancelada depois de confirmar sai da lista, porque não disputa vaga; a confirmação continua gravada.
        IQueryable<InscricaoRecord> naoCanceladas = context.Inscricoes.Where(i => i.Situacao != SituacaoInscricao.Cancelada);
        IQueryable<ManifestacaoDeInteresseRecebida> daChamada = context.ManifestacoesDeInteresse.AsNoTracking()
            .Where(m => m.ProcessoSeletivoId == processoSeletivoId && m.NumeroDaChamada == numeroDaChamada
                && naoCanceladas.Any(i => i.Id == m.InscricaoId));
        OrderedKeysetPage<ManifestacaoDeInteresseRecebida> pagina = await CursorKeyset
            .ApplyAsync(daChamada, CondicoesDoFiltro.Nenhuma, afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);
        return (pagina.Items, pagina.Previous, pagina.Next);
    }

    public void Adicionar(ManifestacaoDeInteresseRecebida manifestacao)
    {
        ArgumentNullException.ThrowIfNull(manifestacao);
        context.ManifestacoesDeInteresse.Add(manifestacao);
    }
}
