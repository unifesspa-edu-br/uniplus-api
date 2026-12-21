namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Lê as avaliações vigentes. Vale o lote mais recente que contém a inscrição, e a avaliação só vale enquanto a
/// inscrição ainda escolhe a edição do lote e ainda concorre à oferta avaliada: uma correção da
/// inscrição depois da importação esconde a avaliação que deixou de bater, até o próximo lote.
/// </summary>
public sealed class AvaliacoesDaEtapaReader : IAvaliacoesDaEtapaReader
{
    private static readonly string[] OrdemDasAreas = [.. AreaDoEnem.Todas];

    private readonly UniPlusDbContext _context;

    public AvaliacoesDaEtapaReader(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<AvaliacoesDaEtapaLidas> ListarAsync(
        Guid etapaProcessoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        Guid[] inscricoes = [.. inscricaoIds];
        IQueryable<RespostaDaInscricaoRecord> edicoes = InscritosDaEdicaoDoEnem.EdicoesEscolhidas(_context.RespostasDaInscricao);
        List<AvaliacaoComEdicao> vigentes = await ConsultarVigentes(etapaProcessoId, inscricoes, edicoes)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ConflitoDaInscricao> conflitos = await ConsultarConflitosAsync(etapaProcessoId, inscricoes, edicoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AvaliacaoVigente> apuradas = await MontarApuradasAsync(vigentes, cancellationToken).ConfigureAwait(false);
        return new AvaliacoesDaEtapaLidas(apuradas, conflitos);
    }

    private async Task<IReadOnlyList<AvaliacaoVigente>> MontarApuradasAsync(
        List<AvaliacaoComEdicao> vigentes, CancellationToken cancellationToken)
    {
        Guid[] lotes = [.. vigentes.Select(a => a.Avaliacao.LoteId).Distinct()];
        Guid[] inscricoes = [.. vigentes.Select(a => a.Avaliacao.InscricaoId).Distinct()];
        List<LancamentoDeNota> lancamentos = await _context.LancamentosDeNota.AsNoTracking()
            .Where(l => lotes.Contains(l.LoteId) && inscricoes.Contains(l.InscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<(Guid LoteId, Guid InscricaoId), LancamentoDeNota> porInscricao = lancamentos.ToLookup(l => (l.LoteId, l.InscricaoId));
        return [.. vigentes.Select(a => Montar(a, porInscricao[(a.Avaliacao.LoteId, a.Avaliacao.InscricaoId)]))
            .OrderBy(a => a.InscricaoId).ThenBy(a => a.OfertaCursoId).ThenBy(a => a.Edicao.Ano)
            .ThenBy(a => a.Edicao.Codigo, StringComparer.Ordinal)];
    }

    private async Task<List<ConflitoDaInscricao>> ConsultarConflitosAsync(
        Guid etapaProcessoId, Guid[] inscricaoIds, IQueryable<RespostaDaInscricaoRecord> edicoes, CancellationToken cancellationToken)
    {
        var consulta = from ocorrencia in _context.Set<OcorrenciaDoLoteDeNotas>().AsNoTracking()
                       join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
                           on new { ocorrencia.LoteId, InscricaoId = ocorrencia.InscricaoId!.Value } equals new { presenca.LoteId, presenca.InscricaoId }
                       join lote in _context.LotesDeNotasDoEnem on ocorrencia.LoteId equals lote.Id
                       where ocorrencia.Tipo == TipoDeOcorrenciaDoLote.Conflito && ocorrencia.InscricaoId != null
                           && lote.EtapaProcessoId == etapaProcessoId && inscricaoIds.Contains(ocorrencia.InscricaoId.Value)
                           && edicoes.Any(r => r.InscricaoId == ocorrencia.InscricaoId && r.ValorCodigo == lote.EdicaoCodigo)
                       select new { InscricaoId = ocorrencia.InscricaoId!.Value, Codigo = lote.EdicaoCodigo };
        var chaves = await consulta.Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. chaves.Select(c => new ConflitoDaInscricao(c.InscricaoId, EdicaoDoEnemDaNota.De(c.Codigo)))
            .OrderBy(c => c.InscricaoId).ThenBy(c => c.Edicao.Ano).ThenBy(c => c.Edicao.Codigo, StringComparer.Ordinal)];
    }

    private IQueryable<AvaliacaoComEdicao> ConsultarVigentes(
        Guid etapaProcessoId, Guid[] inscricaoIds, IQueryable<RespostaDaInscricaoRecord> edicoes) =>
        from avaliacao in _context.AvaliacoesDaEtapa.AsNoTracking()
        join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
            on new { avaliacao.LoteId, avaliacao.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
        join lote in _context.LotesDeNotasDoEnem on avaliacao.LoteId equals lote.Id
        where avaliacao.Situacao == SituacaoDaAvaliacao.Apurada && avaliacao.EtapaProcessoId == etapaProcessoId
            && inscricaoIds.Contains(avaliacao.InscricaoId)
            && edicoes.Any(r => r.InscricaoId == avaliacao.InscricaoId
                && r.ValorCodigo == lote.EdicaoCodigo)
            && _context.Set<InscricaoRecord>().Any(i => i.Id == avaliacao.InscricaoId
                && (i.OfertaCursoId == avaliacao.OfertaCursoId || i.OfertaCursoSegundaOpcaoId == avaliacao.OfertaCursoId))
        select new AvaliacaoComEdicao(avaliacao, lote.EdicaoCodigo);

    private static AvaliacaoVigente Montar(AvaliacaoComEdicao item, IEnumerable<LancamentoDeNota> lancamentos)
    {
        AvaliacaoDaEtapa avaliacao = item.Avaliacao;
        MediaPonderada? media = avaliacao.SomaPonderada is decimal soma && avaliacao.SomaDosPesos is decimal pesos
            ? new MediaPonderada(soma, pesos) : null;
        IReadOnlyList<AreaDaAvaliacao> areas = [.. lancamentos.OrderBy(l => Array.IndexOf(OrdemDasAreas, l.ItemCodigo))
            .Select(l => new AreaDaAvaliacao(l.ItemCodigo, l.Nota, l.Situacao))];
        return new AvaliacaoVigente(avaliacao.InscricaoId, avaliacao.OfertaCursoId, avaliacao.GrupoAreaEnemCodigo,
            EdicaoDoEnemDaNota.De(item.Codigo), avaliacao.Situacao, media, areas);
    }

    private sealed record AvaliacaoComEdicao(AvaliacaoDaEtapa Avaliacao, string Codigo);
}
