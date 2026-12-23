namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

/// <summary>Consulta compartilhada da presença e vigência das inscrições nos lotes.</summary>
internal static class VigenciaDasNotasDoEnem
{
    public static IQueryable<PresencaNoLote> InscricoesVigentes(UniPlusDbContext context)
    {
        return InscricoesVigentes(context, context.LotesDeNotasDoEnem);
    }

    public static IQueryable<PresencaNoLote> InscricoesVigentes(UniPlusDbContext context, IQueryable<LoteDeNotasDoEnem> lotes)
    {
        IQueryable<InscritoDoLoteDeNotas> inscritos = context.Set<InscritoDoLoteDeNotas>();
        IQueryable<OcorrenciaDoLoteDeNotas> conflitos = Conflitos(context);
        return from presenca in IndicarConflito(context, ComNota(context).Union(EmConflito(context)))
               join lote in lotes on presenca.LoteId equals lote.Id
               where !lotes.Any(posterior => posterior.ProcessoSeletivoId == lote.ProcessoSeletivoId
                   && posterior.EtapaProcessoId == lote.EtapaProcessoId && posterior.EdicaoCodigo == lote.EdicaoCodigo
                   && EF.Property<long>(posterior, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                       > EF.Property<long>(lote, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                   && (inscritos.Any(i => i.LoteId == posterior.Id && i.InscricaoId == presenca.InscricaoId)
                       || conflitos.Any(o => o.LoteId == posterior.Id && o.InscricaoId == presenca.InscricaoId)))
               select presenca;
    }

    /// <summary>
    /// Presenças em todas as importações do escopo, para conferir se a inscrição já apareceu. A mesma inscrição pode vir repetida.
    /// </summary>
    public static IQueryable<PresencaNoLote> PresencasDoEscopo(
        UniPlusDbContext context, Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo) =>
        from presenca in IndicarConflito(context, ComNota(context).Concat(EmConflito(context)))
        join lote in context.LotesDeNotasDoEnem on presenca.LoteId equals lote.Id
        where lote.ProcessoSeletivoId == processoSeletivoId
            && lote.EtapaProcessoId == etapaProcessoId
            && lote.EdicaoCodigo == edicaoCodigo
        select presenca;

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
