namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Lê as notas vigentes por inscrição, área e edição, dando precedência às decisões de recurso.
/// </summary>
public sealed class LancamentosDeNotaReader : ILancamentosDeNotaReader
{
    private readonly UniPlusDbContext _context;

    public LancamentosDeNotaReader(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<IReadOnlyList<LancamentoVigente>> ListarVigentesAsync(
        Guid etapaProcessoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);

        Guid[] ids = [.. inscricaoIds];

        IQueryable<RespostaDaInscricaoRecord> edicoes = InscritosDaEdicaoDoEnem.EdicoesEscolhidas(_context.RespostasDaInscricao);
        List<LancamentoVigente> importados = await ConsultarVigentes(etapaProcessoId, ids, edicoes)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<LancamentoVigente> decisoes = await ConsultarDecisoes(etapaProcessoId, ids)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. decisoes.Concat(importados).GroupBy(l => (l.InscricaoId, l.ItemCodigo, l.EdicaoCodigo))
            .Select(g => g.OrderBy(l => l.LoteId.HasValue).ThenByDescending(l => l.Nota).ThenBy(l => l.Situacao).First())];
    }

    // O filtro é sobre a presença, embora a junção já iguale as duas inscrições: assim o banco lê só as presenças
    // das inscrições pedidas, em vez de calcular a vigência de todas.
    // A etapa se filtra pela importação, que a chave estrangeira garante ser a mesma: filtrada no lançamento, um banco sem
    // estatísticas relê a importação inteira a cada inscrição.
    private IQueryable<LancamentoVigente> ConsultarVigentes(
        Guid etapaProcessoId, Guid[] ids, IQueryable<RespostaDaInscricaoRecord> edicoes) =>
        from lancamento in _context.LancamentosDeNota.AsNoTracking()
        join origem in _context.Set<OrigemDeImportacaoDaNota>() on lancamento.Id equals origem.LancamentoId
        join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
            on new { origem.LoteId, lancamento.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
        join lote in _context.LotesDeNotasDoEnem on origem.LoteId equals lote.Id
        where lote.EtapaProcessoId == etapaProcessoId
            && ids.Contains(presenca.InscricaoId)
            && edicoes.Any(r => r.InscricaoId == lancamento.InscricaoId
                && r.ValorCodigo == lote.EdicaoCodigo)
        select new LancamentoVigente(
            lancamento.InscricaoId, lancamento.EtapaProcessoId,
            lancamento.ItemCodigo, lancamento.Nota, lancamento.Situacao,
            origem.LoteId, lote.EdicaoCodigo);

    private IQueryable<LancamentoVigente> ConsultarDecisoes(Guid etapaProcessoId, Guid[] ids) =>
        from lancamento in _context.LancamentosDeNota.AsNoTracking()
        join origem in _context.Set<OrigemDeDecisaoDeRecursoDaNota>() on lancamento.Id equals origem.LancamentoId
        where lancamento.EtapaProcessoId == etapaProcessoId && ids.Contains(lancamento.InscricaoId)
        select new LancamentoVigente(lancamento.InscricaoId, lancamento.EtapaProcessoId, lancamento.ItemCodigo,
            lancamento.Nota, lancamento.Situacao, null, origem.EdicaoCodigo);
}
