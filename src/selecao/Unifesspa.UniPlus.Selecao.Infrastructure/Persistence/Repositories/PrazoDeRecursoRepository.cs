namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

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

    public async Task<IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida>> ObterPrazosDasDecisoesAsync(
        IReadOnlyCollection<Guid> decisoesRecorridasIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decisoesRecorridasIds);
        Guid[] ids = [.. decisoesRecorridasIds.Distinct()];
        Dictionary<Guid, PrazoDaDecisaoRecorrida> prazos = ids.Length == 0
            ? []
            : await PrazosPorDecisao(ids).ToDictionaryAsync(static linha => linha.Key, static linha => linha.Value, cancellationToken).ConfigureAwait(false);
        Guid[] inexistentes = [.. ids.Where(id => !prazos.ContainsKey(id))];

        return inexistentes.Length == 0
            ? prazos
            : throw new InvalidOperationException($"Decisões recorridas inexistentes: {string.Join(", ", inexistentes)}.");
    }

    private IQueryable<KeyValuePair<Guid, PrazoDaDecisaoRecorrida>> PrazosPorDecisao(Guid[] ids) =>
        from decisao in context.DecisoesRecorridas
        join recurso in context.RecursosApresentados on decisao.RecursoId equals recurso.Id
        join prazo in context.PrazosDeRecurso on recurso.PrazoDeRecursoId equals prazo.Id
        where ids.Contains(decisao.Id)
        select new KeyValuePair<Guid, PrazoDaDecisaoRecorrida>(decisao.Id, new(prazo.InicioDaAdmissao, prazo.FimExclusivo, prazo.VersaoConfiguracaoId));
}
