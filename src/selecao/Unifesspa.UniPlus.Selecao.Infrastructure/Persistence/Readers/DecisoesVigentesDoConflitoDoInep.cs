namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class DecisoesVigentesDoConflitoDoInep
{
    public static IQueryable<DecisaoDoConflitoDoInep> Consultar(UniPlusDbContext context) =>
        context.Set<DecisaoDoConflitoDoInep>().AsNoTracking()
            // A decisão substituída permanece como registro histórico.
            .Where(decisao => !context.Set<DecisaoDoConflitoDoInep>().Any(outra => outra.SubstituiId == decisao.Id));
}
