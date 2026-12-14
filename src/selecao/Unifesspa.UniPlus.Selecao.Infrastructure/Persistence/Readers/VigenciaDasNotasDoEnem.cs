namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Consulta compartilhada da presença e vigência das inscrições nos lotes.</summary>
internal static class VigenciaDasNotasDoEnem
{
    public static IQueryable<PresencaNoLote> InscricoesVigentes(UniPlusDbContext context)
    {
        IQueryable<PresencaNoLote> presencas = Presencas(context);
        IQueryable<LoteDeNotasDoEnem> lotes = context.LotesDeNotasDoEnem;
        return InscricoesVigentes(presencas, lotes);
    }

    private static IQueryable<PresencaNoLote> InscricoesVigentes(
        IQueryable<PresencaNoLote> presencas, IQueryable<LoteDeNotasDoEnem> lotes) =>
        from presenca in presencas
        join lote in lotes on presenca.LoteId equals lote.Id
        where !(
            from posterior in lotes
            join outra in presencas on posterior.Id equals outra.LoteId
            where outra.InscricaoId == presenca.InscricaoId
                && posterior.ProcessoSeletivoId == lote.ProcessoSeletivoId
                && posterior.EtapaProcessoId == lote.EtapaProcessoId
                && posterior.EdicaoCodigo == lote.EdicaoCodigo
                && (posterior.ImportadoEm > lote.ImportadoEm
                    || (posterior.ImportadoEm == lote.ImportadoEm
                        && EF.Property<long>(posterior, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)
                            > EF.Property<long>(lote, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)))
            select posterior.Id).Any()
        select presenca;

    private static IQueryable<PresencaNoLote> Presencas(UniPlusDbContext context) =>
        context.Set<InscritoDoLoteDeNotas>()
            .Select(i => new PresencaNoLote(i.LoteId, i.InscricaoId))
            .Union(context.Set<OcorrenciaDoLoteDeNotas>()
                .Where(o => o.Tipo == TipoDeOcorrenciaDoLote.Conflito && o.InscricaoId != null)
                .Select(o => new PresencaNoLote(o.LoteId, o.InscricaoId!.Value)));

    /// <summary>As respostas que guardam as edições do ENEM escolhidas pelas inscrições.</summary>
    public static IQueryable<RespostaDaInscricaoRecord> EdicoesEscolhidas(UniPlusDbContext context) =>
        EdicoesEscolhidas(context.RespostasDaInscricao);

    internal static IQueryable<RespostaDaInscricaoRecord> EdicoesEscolhidas(IQueryable<RespostaDaInscricaoRecord> respostas) =>
        respostas.Where(r => r.OcorrenciaId == null && r.RecursoId == null && r.DadoCodigo == EdicaoDoEnem.Dado);
}

internal sealed record PresencaNoLote(Guid LoteId, Guid InscricaoId);
