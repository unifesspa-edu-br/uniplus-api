namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class AvaliacoesDecididasDoConflito
{
    public static IQueryable<AvaliacaoDecididaDoConflito> Consultar(UniPlusDbContext context) =>
        from decisao in DecisoesVigentesDoConflitoDoInep.Consultar(context)
        join ocorrencia in context.Set<OcorrenciaDoLoteDeNotas>().AsNoTracking() on decisao.OcorrenciaId equals ocorrencia.Id
        join avaliacao in context.Set<AvaliacaoDoConflito>().AsNoTracking()
            on new { decisao.OcorrenciaId, decisao.OfertaCursoId, decisao.LinhaDoConflitoId }
            equals new { avaliacao.OcorrenciaId, avaliacao.OfertaCursoId, avaliacao.LinhaDoConflitoId }
        where ocorrencia.InscricaoId != null
        select new AvaliacaoDecididaDoConflito
        {
            LoteId = ocorrencia.LoteId,
            InscricaoId = ocorrencia.InscricaoId!.Value,
            Avaliacao = avaliacao,
        };
}

internal sealed class AvaliacaoDecididaDoConflito
{
    public string Codigo { get; init; } = string.Empty;
    public required Guid LoteId { get; init; }
    public required Guid InscricaoId { get; init; }
    public required AvaliacaoDoConflito Avaliacao { get; init; }
}
