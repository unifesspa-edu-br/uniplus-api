namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Lê as notas vigentes sem expor de onde vieram. A vigência é a do lote mais recente que contém a inscrição, e
/// o lançamento só vale enquanto a inscrição ainda escolhe a edição do lote: quem trocou de edição
/// depois da importação fica sem nota até a próxima importação.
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
        return await ConsultarVigentes(etapaProcessoId, ids, edicoes).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    // O filtro é sobre a presença, embora a junção já iguale as duas inscrições: assim o banco lê só as presenças
    // das inscrições pedidas, em vez de calcular a vigência de todas.
    // A etapa se filtra pela importação, que a chave estrangeira garante ser a mesma: filtrada no lançamento, um banco sem
    // estatísticas relê a importação inteira a cada inscrição.
    private IQueryable<LancamentoVigente> ConsultarVigentes(
        Guid etapaProcessoId, Guid[] ids, IQueryable<RespostaDaInscricaoRecord> edicoes) =>
        from lancamento in _context.LancamentosDeNota.AsNoTracking()
        join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
            on new { lancamento.OrigemDeImportacao.LoteId, lancamento.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
        join lote in _context.LotesDeNotasDoEnem on lancamento.OrigemDeImportacao.LoteId equals lote.Id
        where lote.EtapaProcessoId == etapaProcessoId
            && ids.Contains(presenca.InscricaoId)
            && edicoes.Any(r => r.InscricaoId == lancamento.InscricaoId
                && r.ValorCodigo == lote.EdicaoCodigo)
        select new LancamentoVigente(
            lancamento.InscricaoId, lancamento.EtapaProcessoId,
            lancamento.ItemCodigo,
            lancamento.Nota,
            lancamento.Situacao,
            lancamento.OrigemDeImportacao.LoteId);
}
