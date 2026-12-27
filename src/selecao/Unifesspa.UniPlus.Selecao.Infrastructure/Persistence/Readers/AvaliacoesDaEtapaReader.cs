namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;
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
        List<AvaliacaoDaEtapa> recursos = await ConsultarRecursos(etapaProcessoId, inscricoes, edicoes).ToListAsync(cancellationToken).ConfigureAwait(false);
        AvaliacaoVigente[] deRecurso = [.. recursos.GroupBy(a => (a.InscricaoId, a.OfertaCursoId, a.EdicaoCodigo)).Select(g => MontarRecurso(g.First()))];
        return new AvaliacoesDaEtapaLidas([.. apuradas, .. deRecurso], conflitos);
    }

    private async Task<IReadOnlyList<AvaliacaoVigente>> MontarApuradasAsync(
        List<AvaliacaoComEdicao> vigentes, CancellationToken cancellationToken)
    {
        Guid[] lotes = [.. vigentes.Select(a => a.Avaliacao.LoteId!.Value).Distinct()];
        Guid[] inscricoes = [.. vigentes.Select(a => a.Avaliacao.InscricaoId).Distinct()];
        List<LancamentoDeNota> lancamentos = await _context.LancamentosDeNota.AsNoTracking()
            .Include(l => l.OrigemDeImportacao)
            .Where(l => l.OrigemDeImportacao != null && lotes.Contains(l.OrigemDeImportacao.LoteId) && inscricoes.Contains(l.InscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<(Guid LoteId, Guid InscricaoId), LancamentoDeNota> porInscricao = lancamentos.ToLookup(l => (l.OrigemDeImportacao?.LoteId ?? Guid.Empty, l.InscricaoId));
        return [.. vigentes.Select(a => Montar(a, porInscricao[(a.Avaliacao.LoteId!.Value, a.Avaliacao.InscricaoId)]))
            .OrderBy(a => a.InscricaoId).ThenBy(a => a.OfertaCursoId).ThenBy(a => a.Edicao.Ano)
            .ThenBy(a => a.Edicao.Codigo, StringComparer.Ordinal)];
    }

    private async Task<List<ConflitoDaInscricao>> ConsultarConflitosAsync(
        Guid etapaProcessoId, Guid[] inscricaoIds, IQueryable<RespostaDaInscricaoRecord> edicoes, CancellationToken cancellationToken)
    {
        var consulta = from presenca in VigenciaDasNotasDoEnem.ConflitosVigentes(_context)
                       join lote in _context.LotesDeNotasDoEnem on presenca.LoteId equals lote.Id
                       where lote.EtapaProcessoId == etapaProcessoId && inscricaoIds.Contains(presenca.InscricaoId)
                           && edicoes.Any(r => r.InscricaoId == presenca.InscricaoId && r.ValorCodigo == lote.EdicaoCodigo)
                       select new { presenca.InscricaoId, Codigo = lote.EdicaoCodigo };
        var chaves = await consulta.Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. chaves.Select(c => new ConflitoDaInscricao(c.InscricaoId, EdicaoDoEnemDaNota.De(c.Codigo)))
            .OrderBy(c => c.InscricaoId).ThenBy(c => c.Edicao.Ano).ThenBy(c => c.Edicao.Codigo, StringComparer.Ordinal)];
    }

    // O filtro de inscrição é sobre a presença, embora a junção já iguale as duas: assim o banco lê só as presenças das inscrições
    // pedidas. A etapa se filtra pela importação, que a chave estrangeira garante ser a mesma: filtrada na avaliação, um banco sem
    // estatísticas relê a importação a cada inscrição.
    private IQueryable<AvaliacaoComEdicao> ConsultarVigentes(
        Guid etapaProcessoId, Guid[] inscricaoIds, IQueryable<RespostaDaInscricaoRecord> edicoes) =>
        from avaliacao in _context.AvaliacoesDaEtapa.AsNoTracking()
        join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(_context)
            on new { avaliacao.LoteId, avaliacao.InscricaoId } equals new { LoteId = (Guid?)presenca.LoteId, presenca.InscricaoId }
        join lote in _context.LotesDeNotasDoEnem on avaliacao.LoteId equals lote.Id
        where avaliacao.Situacao == SituacaoDaAvaliacao.Apurada && lote.EtapaProcessoId == etapaProcessoId
            && inscricaoIds.Contains(presenca.InscricaoId)
            && edicoes.Any(r => r.InscricaoId == avaliacao.InscricaoId
                && r.ValorCodigo == lote.EdicaoCodigo)
            && _context.Set<InscricaoRecord>().Any(i => i.Id == avaliacao.InscricaoId
                && (i.OfertaCursoId == avaliacao.OfertaCursoId || i.OfertaCursoSegundaOpcaoId == avaliacao.OfertaCursoId))
        select new AvaliacaoComEdicao(avaliacao, lote.EdicaoCodigo);

    private IQueryable<AvaliacaoDaEtapa> ConsultarRecursos(Guid etapaId, Guid[] inscricoes, IQueryable<RespostaDaInscricaoRecord> edicoes) =>
        _context.AvaliacoesDaEtapa.AsNoTracking().Where(a => a.DecisaoId != null && a.EtapaProcessoId == etapaId
            && inscricoes.Contains(a.InscricaoId) && edicoes.Any(r => r.InscricaoId == a.InscricaoId && r.ValorCodigo == a.EdicaoCodigo)
            && _context.Set<InscricaoRecord>().Any(i => i.Id == a.InscricaoId
                && (i.OfertaCursoId == a.OfertaCursoId || i.OfertaCursoSegundaOpcaoId == a.OfertaCursoId)))
            .OrderByDescending(a => EF.Property<long>(a, AvaliacaoDaEtapaConfiguration.OrdemDeRegistro));

    private static AvaliacaoVigente MontarRecurso(AvaliacaoDaEtapa avaliacao) =>
        new(avaliacao.InscricaoId, avaliacao.OfertaCursoId, avaliacao.GrupoAreaEnemCodigo,
            EdicaoDoEnemDaNota.De(avaliacao.EdicaoCodigo!), avaliacao.Situacao,
            new MediaPonderada(avaliacao.SomaPonderada!.Value, avaliacao.SomaDosPesos!.Value),
            AvaliacaoDaEtapa.LerAreasDaReapuracao(avaliacao.AreasDaReapuracao!), true);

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
