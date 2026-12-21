namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class LeitorDosConflitosDoRetornoDoInep(UniPlusDbContext context) : ILeitorDosConflitosDoRetornoDoInep
{
    public async Task<IReadOnlyList<ConflitoDoRetornoDoInep>> ListarAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, CancellationToken cancellationToken = default)
    {
        List<Cabecalho> cabecalhos = await Consultar(processoSeletivoId, etapaProcessoId, edicaoCodigo)
            .Where(c => c.Vigente).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await MontarAsync(cabecalhos, true, cancellationToken).ConfigureAwait(false);
    }

    public Task<ConflitoDoRetornoDoInep?> ObterAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, Guid ocorrenciaId, CancellationToken cancellationToken = default) =>
        ObterAsync(processoSeletivoId, etapaProcessoId, edicaoCodigo, ocorrenciaId, true, cancellationToken);

    public Task<ConflitoDoRetornoDoInep?> ObterParaDecisaoAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, Guid ocorrenciaId, CancellationToken cancellationToken = default) =>
        ObterAsync(processoSeletivoId, etapaProcessoId, edicaoCodigo, ocorrenciaId, false, cancellationToken);

    private async Task<ConflitoDoRetornoDoInep?> ObterAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, Guid ocorrenciaId, bool incluirDecisoes, CancellationToken cancellationToken)
    {
        Cabecalho? cabecalho = await Consultar(processoSeletivoId, etapaProcessoId, edicaoCodigo)
            .SingleOrDefaultAsync(c => c.OcorrenciaId == ocorrenciaId, cancellationToken).ConfigureAwait(false);
        if (cabecalho is null) return null;
        return (await MontarAsync([cabecalho], incluirDecisoes, cancellationToken).ConfigureAwait(false))[0];
    }

    private IQueryable<Cabecalho> Consultar(Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo)
    {
        IQueryable<PresencaNoLote> vigentes = VigenciaDasNotasDoEnem.InscricoesVigentes(context);
        return from ocorrencia in OcorrenciasDeConflitoDoEscopo(processoSeletivoId, etapaProcessoId, edicaoCodigo)
               join inscricao in context.Set<InscricaoRecord>().AsNoTracking() on ocorrencia.InscricaoId equals inscricao.Id
               select new Cabecalho
               {
                   OcorrenciaId = ocorrencia.Id,
                   LoteId = ocorrencia.LoteId,
                   InscricaoId = inscricao.Id,
                   VersaoFormularioId = inscricao.VersaoFormularioId,
                   NumeroDeInscricao = inscricao.NumeroInscricao,
                   OfertaCursoId = inscricao.OfertaCursoId,
                   OfertaCursoSegundaOpcaoId = inscricao.OfertaCursoSegundaOpcaoId,
                   Vigente = vigentes.Any(p => p.LoteId == ocorrencia.LoteId && p.InscricaoId == inscricao.Id),
               };
    }

    private IQueryable<OcorrenciaDoLoteDeNotas> OcorrenciasDeConflitoDoEscopo(Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo) =>
        from ocorrencia in context.Set<OcorrenciaDoLoteDeNotas>().AsNoTracking()
        join lote in context.LotesDeNotasDoEnem.AsNoTracking() on ocorrencia.LoteId equals lote.Id
        where lote.ProcessoSeletivoId == processoSeletivoId && lote.EtapaProcessoId == etapaProcessoId
            && lote.EdicaoCodigo == edicaoCodigo && ocorrencia.Tipo == TipoDeOcorrenciaDoLote.Conflito
        select ocorrencia;

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInep>> MontarAsync(List<Cabecalho> cabecalhos, bool incluirDecisoes, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. cabecalhos.Select(c => c.OcorrenciaId)];
        List<LinhaDoConflitoDoRetorno> linhas = await context.Set<LinhaDoConflitoDoRetorno>().AsNoTracking()
            .Where(l => ids.Contains(l.OcorrenciaId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] linhasIds = [.. linhas.Select(l => l.Id)];
        List<NotaDaLinhaDoConflito> notas = await context.Set<NotaDaLinhaDoConflito>().AsNoTracking()
            .Where(n => linhasIds.Contains(n.LinhaDoConflitoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<AvaliacaoDoConflito> avaliacoes = await context.Set<AvaliacaoDoConflito>().AsNoTracking()
            .Where(a => ids.Contains(a.OcorrenciaId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<DecisaoDaOcorrencia> decisoes = incluirDecisoes
            ? await ConsultarDecisoes(ids).ToListAsync(cancellationToken).ConfigureAwait(false) : [];
        return Montar(cabecalhos, linhas, notas, avaliacoes, decisoes);
    }

    private IQueryable<DecisaoDaOcorrencia> ConsultarDecisoes(Guid[] ids) =>
        from decisao in DecisoesVigentesDoConflitoDoInep.Consultar(context)
        join linha in context.Set<LinhaDoConflitoDoRetorno>().AsNoTracking() on decisao.LinhaDoConflitoId equals linha.Id
        where ids.Contains(decisao.OcorrenciaId)
        select new DecisaoDaOcorrencia(decisao.OcorrenciaId, new DecisaoVigenteDoConflito(decisao.Id,
            decisao.OfertaCursoId, linha.Id, linha.NumeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm, decisao.Justificativa));

    private static IReadOnlyList<ConflitoDoRetornoDoInep> Montar(List<Cabecalho> cabecalhos,
        List<LinhaDoConflitoDoRetorno> linhas, List<NotaDaLinhaDoConflito> notas,
        List<AvaliacaoDoConflito> avaliacoes, List<DecisaoDaOcorrencia> decisoes)
    {
        ILookup<Guid, NotaDaLinhaDoConflito> notasPorLinha = notas.ToLookup(n => n.LinhaDoConflitoId);
        ILookup<Guid, AvaliacaoDoConflito> avaliacoesPorLinha = avaliacoes.ToLookup(a => a.LinhaDoConflitoId);
        ILookup<Guid, LinhaDoConflitoDoRetorno> linhasPorOcorrencia = linhas.ToLookup(l => l.OcorrenciaId);
        ILookup<Guid, DecisaoVigenteDoConflito> decisoesPorOcorrencia = decisoes.ToLookup(d => d.OcorrenciaId, d => d.Decisao);
        return [.. cabecalhos.Select(c => MontarConflito(c, linhasPorOcorrencia[c.OcorrenciaId],
            notasPorLinha, avaliacoesPorLinha, decisoesPorOcorrencia[c.OcorrenciaId]))
            .OrderBy(c => c.Inscricao.NumeroDeInscricao, StringComparer.Ordinal)];
    }

    private static ConflitoDoRetornoDoInep MontarConflito(Cabecalho cabecalho, IEnumerable<LinhaDoConflitoDoRetorno> linhas,
        ILookup<Guid, NotaDaLinhaDoConflito> notas, ILookup<Guid, AvaliacaoDoConflito> avaliacoes,
        IEnumerable<DecisaoVigenteDoConflito> decisoes) =>
        new(cabecalho.OcorrenciaId, cabecalho.LoteId, new(cabecalho.InscricaoId, cabecalho.NumeroDeInscricao,
            cabecalho.VersaoFormularioId, cabecalho.OfertaCursoId, cabecalho.OfertaCursoSegundaOpcaoId), cabecalho.Vigente, cabecalho.CursosAtuais(),
            [.. linhas.OrderBy(l => l.NumeroDaLinha).Select(l => new LinhaDoConflito(l.Id, l.NumeroDaLinha, l.NumeroDeInscricaoNoEnem,
                [.. notas[l.Id].Select(n => new NotaDoConflito(n.AreaCodigo, n.Nota, n.Situacao))],
                [.. avaliacoes[l.Id].Where(a => cabecalho.IncluiCurso(a.OfertaCursoId))
                    .Select(a => new AvaliacaoDaLinhaDoConflito(a.OfertaCursoId, a.GrupoAreaEnemCodigo, a.SomaPonderada, a.SomaDosPesos))]))],
            [.. decisoes.Where(d => cabecalho.IncluiCurso(d.OfertaCursoId))]);

    private sealed class Cabecalho
    {
        public required Guid OcorrenciaId { get; init; }
        public required Guid LoteId { get; init; }
        public required Guid InscricaoId { get; init; }
        public required Guid VersaoFormularioId { get; init; }
        public required string? NumeroDeInscricao { get; init; }
        public required Guid? OfertaCursoId { get; init; }
        public required Guid? OfertaCursoSegundaOpcaoId { get; init; }
        public required bool Vigente { get; init; }

        public IReadOnlyList<Guid> CursosAtuais() =>
            [.. new[] { OfertaCursoId, OfertaCursoSegundaOpcaoId }.Where(id => id.HasValue).Select(id => id!.Value).Distinct()];

        public bool IncluiCurso(Guid id) => OfertaCursoId == id || OfertaCursoSegundaOpcaoId == id;
    }

    private sealed record DecisaoDaOcorrencia(Guid OcorrenciaId, DecisaoVigenteDoConflito Decisao);
}
