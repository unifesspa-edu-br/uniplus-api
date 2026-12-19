namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal static class ConflitosPendentesDoRetornoDoInep
{
    public static IQueryable<Guid> Consultar(UniPlusDbContext context)
    {
        IQueryable<DecisaoDoConflitoDoInep> decisoes = DecisoesVigentesDoConflitoDoInep.Consultar(context);
        return from ocorrencia in context.Set<OcorrenciaDoLoteDeNotas>().AsNoTracking()
               join inscricao in context.Set<InscricaoRecord>().AsNoTracking() on ocorrencia.InscricaoId equals inscricao.Id
               where ocorrencia.Tipo == TipoDeOcorrenciaDoLote.Conflito
                   && ((inscricao.OfertaCursoId != null && !decisoes.Any(d => d.OcorrenciaId == ocorrencia.Id && d.OfertaCursoId == inscricao.OfertaCursoId))
                       || (inscricao.OfertaCursoSegundaOpcaoId != null && !decisoes.Any(d => d.OcorrenciaId == ocorrencia.Id && d.OfertaCursoId == inscricao.OfertaCursoSegundaOpcaoId)))
               select ocorrencia.Id;
    }
}
