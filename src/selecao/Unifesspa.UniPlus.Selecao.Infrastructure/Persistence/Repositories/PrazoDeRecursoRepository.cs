namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class PrazoDeRecursoRepository(UniPlusDbContext context) : IPrazoDeRecursoRepository
{
    public void Adicionar(PrazoDeRecurso prazo)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        context.PrazosDeRecurso.Add(prazo);
    }

    public Task<PrazoDeRecurso?> ObterDoProcessoAsync(Guid processoSeletivoId, Guid prazoId, CancellationToken cancellationToken = default) =>
        context.PrazosDeRecurso
            .AsNoTracking()
            .SingleOrDefaultAsync(prazo => prazo.Id == prazoId && prazo.ProcessoSeletivoId == processoSeletivoId, cancellationToken);

    public async Task<IReadOnlyList<PrazoDeRecurso>> ListarDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        await context.PrazosDeRecurso
            .AsNoTracking()
            .Where(prazo => prazo.ProcessoSeletivoId == processoSeletivoId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
