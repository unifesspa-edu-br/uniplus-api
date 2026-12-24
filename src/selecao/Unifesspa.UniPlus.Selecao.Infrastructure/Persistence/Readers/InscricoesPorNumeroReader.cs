namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class InscricoesPorNumeroReader(UniPlusDbContext contexto) : IInscricoesPorNumeroReader
{
    private static readonly KeysetSort<InscricaoComNumero> Ordem = new(
        [KeysetSortColumn<InscricaoComNumero>.For("numeroInscricao", static i => i.Numero, static i => i.Numero)],
        static (partes, id) => new InscricaoComNumero { Id = id, Numero = partes[0] },
        CondicoesDoFiltro.Nenhuma);

    public async Task<PaginaDeInscricoesPorNumero> PaginarAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, PontoDaPagina ponto, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ponto);
        OrderedKeysetPage<InscricaoComNumero> pagina = await OrderedKeysetCursor
            .ApplyAsync(Inscricoes(processoSeletivoId, inscricaoIds), Ordem, ponto.AfterSortKey, ponto.AfterId, ponto.Limit, ponto.Direction, cancellationToken)
            .ConfigureAwait(false);

        return new(pagina.Items, pagina.Previous, pagina.Next);
    }

    // Só o rascunho não tem número, e a ordenação não aceita nulo (ADR-0095).
    private IQueryable<InscricaoComNumero> Inscricoes(Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds) =>
        contexto.Inscricoes.AsNoTracking()
            .Where(inscricao => inscricao.ProcessoSeletivoId == processoSeletivoId && inscricaoIds.Contains(inscricao.Id))
            .Select(static inscricao => new InscricaoComNumero { Id = inscricao.Id, Numero = inscricao.NumeroInscricao ?? string.Empty });
}
