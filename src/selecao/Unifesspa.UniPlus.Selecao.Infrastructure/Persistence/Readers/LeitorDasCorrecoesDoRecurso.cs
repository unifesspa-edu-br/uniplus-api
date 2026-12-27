namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LeitorDasCorrecoesDoRecurso(UniPlusDbContext dbContext) : ILeitorDasCorrecoesDoRecurso
{
    public Task<int> ContarPorAplicarAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        (from decisao in dbContext.Set<DecisaoDeRecurso>().AsNoTracking()
         join julgamento in dbContext.Set<JulgamentoDeRecurso>() on decisao.JulgamentoId equals julgamento.Id
         where julgamento.ProcessoSeletivoId == processoSeletivoId
             && dbContext.Set<NotaDaProposta>().Any(nota => nota.PropostaId == decisao.PropostaId)
             && !dbContext.Set<DecisaoComNotaProcessada>().Any(processada => processada.DecisaoId == decisao.Id)
         select decisao.Id).CountAsync(cancellationToken);
}
