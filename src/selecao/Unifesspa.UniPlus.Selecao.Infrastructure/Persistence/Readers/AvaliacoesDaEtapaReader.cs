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

    public async Task<IReadOnlyList<AvaliacaoVigente>> ListarVigentesAsync(
        Guid etapaProcessoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);

        Guid[] ids = [.. inscricaoIds];
        IQueryable<RespostaDaInscricaoRecord> edicoes = InscritosDaEdicaoDoEnem.EdicoesEscolhidas(_context.RespostasDaInscricao);
        IQueryable<AvaliacaoComEdicao> consulta = ConsultarVigentes(etapaProcessoId, ids, edicoes);
        List<AvaliacaoComEdicao> vigentes = await consulta.ToListAsync(cancellationToken).ConfigureAwait(false);
        List<AvaliacaoDecididaDoConflito> decisoes = await ConsultarDecisoesAsync(etapaProcessoId, ids, edicoes, cancellationToken).ConfigureAwait(false);
        List<AvaliacaoComEdicao> avaliacoes = [.. vigentes.Where(a => !decisoes.Exists(d => Corresponde(a, d)))];
        List<AvaliacaoVigente> decididas = await MontarDecididasAsync(decisoes, cancellationToken).ConfigureAwait(false);
        return await MontarResultadoAsync(avaliacoes, decididas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<AvaliacaoVigente>> MontarResultadoAsync(List<AvaliacaoComEdicao> avaliacoes,
        List<AvaliacaoVigente> decididas, CancellationToken cancellationToken)
    {
        Guid[] lotes = [.. avaliacoes.Select(a => a.Avaliacao.LoteId).Distinct()];
        Guid[] inscricoes = [.. avaliacoes.Select(a => a.Avaliacao.InscricaoId).Distinct()];
        List<LancamentoDeNota> lancamentos = await _context.LancamentosDeNota.AsNoTracking()
            .Where(l => lotes.Contains(l.LoteId) && inscricoes.Contains(l.InscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<(Guid LoteId, Guid InscricaoId), LancamentoDeNota> porInscricao = lancamentos.ToLookup(l => (l.LoteId, l.InscricaoId));
        return Ordenar(avaliacoes, decididas, porInscricao);
    }

    private static IReadOnlyList<AvaliacaoVigente> Ordenar(List<AvaliacaoComEdicao> avaliacoes,
        List<AvaliacaoVigente> decididas, ILookup<(Guid LoteId, Guid InscricaoId), LancamentoDeNota> porInscricao) =>
        [.. avaliacoes.Select(a => Montar(a, porInscricao[(a.Avaliacao.LoteId, a.Avaliacao.InscricaoId)]))
            .Concat(decididas).OrderBy(a => a.InscricaoId).ThenBy(a => a.OfertaCursoId).ThenBy(a => a.Edicao.Ano)
            .ThenBy(a => a.Edicao.Codigo, StringComparer.Ordinal)];

    // O filtro é sobre a presença, embora a junção já iguale as duas inscrições: assim o banco lê só as presenças
    // das inscrições pedidas, em vez de calcular a vigência de todas.
    private async Task<List<AvaliacaoDecididaDoConflito>> ConsultarDecisoesAsync(
        Guid etapa, Guid[] ids, IQueryable<RespostaDaInscricaoRecord> edicoes, CancellationToken cancellationToken)
    {
        IQueryable<AvaliacaoDecididaDoConflito> consulta =
            from decisao in AvaliacoesDecididasDoConflito.Consultar(_context)
            join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
                on new { decisao.LoteId, decisao.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
            join lote in _context.LotesDeNotasDoEnem on decisao.LoteId equals lote.Id
            where lote.EtapaProcessoId == etapa && ids.Contains(presenca.InscricaoId)
                && edicoes.Any(r => r.InscricaoId == decisao.InscricaoId && r.ValorCodigo == lote.EdicaoCodigo)
                && _context.Set<InscricaoRecord>().Any(i => i.Id == decisao.InscricaoId
                    && (i.OfertaCursoId == decisao.Avaliacao.OfertaCursoId || i.OfertaCursoSegundaOpcaoId == decisao.Avaliacao.OfertaCursoId))
            select new AvaliacaoDecididaDoConflito { LoteId = decisao.LoteId, InscricaoId = decisao.InscricaoId, Avaliacao = decisao.Avaliacao, Codigo = lote.EdicaoCodigo };
        return await consulta.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<AvaliacaoVigente>> MontarDecididasAsync(
        List<AvaliacaoDecididaDoConflito> decisoes, CancellationToken cancellationToken)
    {
        Guid[] linhas = [.. decisoes.Select(d => d.Avaliacao.LinhaDoConflitoId).Distinct()];
        List<NotaDaLinhaDoConflito> notas = await _context.Set<NotaDaLinhaDoConflito>().AsNoTracking()
            .Where(n => linhas.Contains(n.LinhaDoConflitoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. decisoes.Select(d => MontarDecidida(d, d.Codigo, notas))];
    }

    private static bool Corresponde(AvaliacaoComEdicao item, AvaliacaoDecididaDoConflito decidida) =>
        item.Avaliacao.LoteId == decidida.LoteId && item.Avaliacao.InscricaoId == decidida.InscricaoId
        && item.Avaliacao.OfertaCursoId == decidida.Avaliacao.OfertaCursoId;

    private static AvaliacaoVigente MontarDecidida(AvaliacaoDecididaDoConflito decidida, string codigo, List<NotaDaLinhaDoConflito> notas)
    {
        AvaliacaoDoConflito avaliacao = decidida.Avaliacao;
        AreaDaAvaliacao[] areas = [.. notas.Where(n => n.LinhaDoConflitoId == avaliacao.LinhaDoConflitoId)
            .OrderBy(n => Array.IndexOf(OrdemDasAreas, n.AreaCodigo))
            .Select(n => new AreaDaAvaliacao(n.AreaCodigo, n.Nota, n.Situacao))];
        return new AvaliacaoVigente(decidida.InscricaoId, avaliacao.OfertaCursoId, avaliacao.GrupoAreaEnemCodigo,
            EdicaoDoEnemDaNota.De(codigo), SituacaoDaAvaliacao.Apurada, new MediaPonderada(avaliacao.SomaPonderada, avaliacao.SomaDosPesos), areas);
    }

    // O filtro de inscrição é sobre a presença pelo mesmo motivo de ConsultarDecisoesAsync. A etapa se filtra pela importação, que a
    // chave estrangeira garante ser a mesma: filtrada na avaliação, um banco sem estatísticas relê a importação a cada inscrição.
    private IQueryable<AvaliacaoComEdicao> ConsultarVigentes(
        Guid etapaProcessoId, Guid[] ids, IQueryable<RespostaDaInscricaoRecord> edicoes) =>
        from avaliacao in _context.AvaliacoesDaEtapa.AsNoTracking()
        join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
            on new { avaliacao.LoteId, avaliacao.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
        join lote in _context.LotesDeNotasDoEnem on avaliacao.LoteId equals lote.Id
        where lote.EtapaProcessoId == etapaProcessoId
            && ids.Contains(presenca.InscricaoId)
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
        IReadOnlyList<AreaDaAvaliacao> areas = avaliacao.Situacao == SituacaoDaAvaliacao.EmConflito ? [] :
            [.. lancamentos.OrderBy(l => Array.IndexOf(OrdemDasAreas, l.ItemCodigo))
                .Select(l => new AreaDaAvaliacao(l.ItemCodigo, l.Nota, l.Situacao))];
        return new AvaliacaoVigente(avaliacao.InscricaoId, avaliacao.OfertaCursoId, avaliacao.GrupoAreaEnemCodigo,
            EdicaoDoEnemDaNota.De(item.Codigo), avaliacao.Situacao, media, areas);
    }

    private sealed record AvaliacaoComEdicao(AvaliacaoDaEtapa Avaliacao, string Codigo);
}
