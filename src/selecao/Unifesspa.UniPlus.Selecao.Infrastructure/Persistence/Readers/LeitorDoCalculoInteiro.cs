namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Lê sem rastreamento e com uma consulta por coleção: numa consulta só, cada participação se repetiria para cada colocação, edição e
/// eliminação dela.
/// </summary>
public sealed class LeitorDoCalculoInteiro(UniPlusDbContext dbContext) : ILeitorDoCalculoInteiro
{
    public Task<CalculoDaClassificacao?> LerAsync(Guid processoId, Guid calculoId, CancellationToken cancellationToken = default) =>
        dbContext.CalculosDaClassificacao.AsNoTracking().AsSplitQuery()
            .Include(static c => c.Inscricoes)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Vagas)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Vaga)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Colocacoes)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Edicoes).ThenInclude(static e => e.Eliminacoes)
            .SingleOrDefaultAsync(c => c.Id == calculoId && c.ProcessoSeletivoId == processoId, cancellationToken);
}
