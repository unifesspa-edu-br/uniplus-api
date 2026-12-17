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
        IQueryable<PresencaNoLote> presencas = Presencas(context);
        return from presenca in presencas
               join lote in lotes on presenca.LoteId equals lote.Id
               where !(
                   from posterior in lotes
                   join outra in presencas on posterior.Id equals outra.LoteId
                   where outra.InscricaoId == presenca.InscricaoId && posterior.ProcessoSeletivoId == lote.ProcessoSeletivoId
                       && posterior.EtapaProcessoId == lote.EtapaProcessoId
                       && posterior.EdicaoCodigo == lote.EdicaoCodigo
                       && EF.Property<long>(posterior, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                           > EF.Property<long>(lote, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                   select posterior.Id).Any()
               select presenca;
    }

    public static IQueryable<PresencaNoLote> PresencasDoEscopo(
        UniPlusDbContext context, Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo) =>
        from presenca in Presencas(context)
        join lote in context.LotesDeNotasDoEnem on presenca.LoteId equals lote.Id
        where lote.ProcessoSeletivoId == processoSeletivoId
            && lote.EtapaProcessoId == etapaProcessoId
            && lote.EdicaoCodigo == edicaoCodigo
        select presenca;

    private static IQueryable<PresencaNoLote> Presencas(UniPlusDbContext context) =>
        context.Set<InscritoDoLoteDeNotas>()
            .Select(i => new { i.LoteId, i.InscricaoId })
            .Union(context.Set<OcorrenciaDoLoteDeNotas>()
                .Where(o => o.Tipo == TipoDeOcorrenciaDoLote.Conflito && o.InscricaoId != null)
                .Select(o => new { o.LoteId, InscricaoId = o.InscricaoId!.Value }))
            .Select(presenca => new PresencaNoLote
            {
                LoteId = presenca.LoteId,
                InscricaoId = presenca.InscricaoId,
                Conflito = context.Set<OcorrenciaDoLoteDeNotas>().Any(o => o.LoteId == presenca.LoteId
                    && o.InscricaoId == presenca.InscricaoId && o.Tipo == TipoDeOcorrenciaDoLote.Conflito)
            });

}

internal sealed record PresencaNoLote
{
    public Guid LoteId { get; init; }

    public Guid InscricaoId { get; init; }

    public bool Conflito { get; init; }
}
