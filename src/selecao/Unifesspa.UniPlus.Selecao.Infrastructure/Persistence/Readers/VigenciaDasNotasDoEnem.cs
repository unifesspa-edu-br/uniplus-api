namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Consulta compartilhada da presença e vigência das inscrições nos lotes.</summary>
internal static class VigenciaDasNotasDoEnem
{
    public static IQueryable<PresencaNoLote> InscricoesVigentes(UniPlusDbContext context)
    {
        return InscricoesVigentes(context, context.LotesDeNotasDoEnem);
    }

    public static IQueryable<PresencaNoLote> InscricoesVigentes(UniPlusDbContext context, IQueryable<LoteDeNotasDoEnem> lotes) =>
        Vigentes(context, lotes, ComNota(context).Union(EmConflito(context)));

    /// <summary>
    /// Só as inscrições em conflito. Quem já parte de um conflito não precisa das que vieram com nota, e o banco o procura pelo índice.
    /// </summary>
    public static IQueryable<PresencaNoLote> ConflitosVigentes(UniPlusDbContext context) =>
        Vigentes(context, context.LotesDeNotasDoEnem, EmConflito(context));

    private static IQueryable<PresencaNoLote> Vigentes(
        UniPlusDbContext context, IQueryable<LoteDeNotasDoEnem> lotes, IQueryable<PresencaNoLote> presencas)
    {
        IQueryable<InscritoDoLoteDeNotas> inscritos = context.Set<InscritoDoLoteDeNotas>();
        IQueryable<OcorrenciaDoLoteDeNotas> conflitos = Conflitos(context);
        return from presenca in IndicarConflito(context, presencas)
               join lote in lotes on presenca.LoteId equals lote.Id
               where !lotes.Any(posterior => posterior.ProcessoSeletivoId == lote.ProcessoSeletivoId
                   && posterior.EtapaProcessoId == lote.EtapaProcessoId && posterior.EdicaoCodigo == lote.EdicaoCodigo
                   && EF.Property<long>(posterior, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                       > EF.Property<long>(lote, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                   && (inscritos.Any(i => i.LoteId == posterior.Id && i.InscricaoId == presenca.InscricaoId)
                       || conflitos.Any(o => o.LoteId == posterior.Id && o.InscricaoId == presenca.InscricaoId)))
               select presenca;
    }

    /// <summary>As inscrições que não apareceram em nenhuma importação da edição, com nota ou em conflito.</summary>
    /// <remarks>As duas buscas são separadas para o banco procurar cada inscrição pelo índice, sem juntar antes as duas tabelas.</remarks>
    public static IQueryable<InscricaoRecord> SemPresencaNoEscopo(
        UniPlusDbContext context, IQueryable<InscricaoRecord> inscricoes, Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo)
    {
        IQueryable<Guid> lotes = context.LotesDeNotasDoEnem
            .Where(l => l.ProcessoSeletivoId == processoSeletivoId && l.EtapaProcessoId == etapaProcessoId && l.EdicaoCodigo == edicaoCodigo)
            .Select(l => l.Id);
        IQueryable<PresencaNoLote> comNota = ComNota(context);
        IQueryable<PresencaNoLote> emConflito = EmConflito(context);
        return inscricoes.Where(inscricao => !comNota.Any(p => p.InscricaoId == inscricao.Id && lotes.Contains(p.LoteId))
            && !emConflito.Any(p => p.InscricaoId == inscricao.Id && lotes.Contains(p.LoteId)));
    }

    private static IQueryable<PresencaNoLote> ComNota(UniPlusDbContext context) =>
        context.Set<InscritoDoLoteDeNotas>()
            .Select(i => new PresencaNoLote { LoteId = i.LoteId, InscricaoId = i.InscricaoId });

    private static IQueryable<PresencaNoLote> EmConflito(UniPlusDbContext context) =>
        Conflitos(context).Select(o => new PresencaNoLote { LoteId = o.LoteId, InscricaoId = o.InscricaoId!.Value });

    // Todo conflito tem inscrição, mas a coluna aceita nulo. Sem o "!= null", o EF acrescenta à comparação um
    // "OU os dois são nulos", e o banco deixa de usar o índice e percorre a tabela para cada inscrição.
    private static IQueryable<OcorrenciaDoLoteDeNotas> Conflitos(UniPlusDbContext context) =>
        context.Set<OcorrenciaDoLoteDeNotas>()
            .Where(o => o.Tipo == TipoDeOcorrenciaDoLote.Conflito && o.InscricaoId != null);

    private static IQueryable<PresencaNoLote> IndicarConflito(UniPlusDbContext context, IQueryable<PresencaNoLote> presencas)
    {
        IQueryable<OcorrenciaDoLoteDeNotas> conflitos = Conflitos(context);
        return presencas.Select(presenca => new PresencaNoLote
        {
            LoteId = presenca.LoteId,
            InscricaoId = presenca.InscricaoId,
            Conflito = conflitos.Any(o => o.LoteId == presenca.LoteId && o.InscricaoId == presenca.InscricaoId),
        });
    }
}

internal sealed record PresencaNoLote
{
    public Guid LoteId { get; init; }

    public Guid InscricaoId { get; init; }

    public bool Conflito { get; init; }
}
