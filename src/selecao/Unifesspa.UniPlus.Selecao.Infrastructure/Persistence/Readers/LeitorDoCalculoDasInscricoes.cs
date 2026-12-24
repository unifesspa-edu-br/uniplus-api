namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Filtra no banco as participações pelas inscrições informadas: o cálculo inteiro tem dezenas de milhares. Uma consulta por coleção
/// evita repetir cada participação para cada edição e cada eliminação dela.
/// </summary>
public sealed class LeitorDoCalculoDasInscricoes(UniPlusDbContext dbContext) : ILeitorDoCalculoDasInscricoes
{
    public Task<CalculoDaClassificacao?> LerAsync(
        Guid processoId, Guid calculoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        return dbContext.CalculosDaClassificacao.AsNoTracking().AsSplitQuery()
            .Include(c => c.Inscricoes.Where(i => inscricaoIds.Contains(i.InscricaoId)))
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Vagas)
            .Include(static c => c.Ofertas).ThenInclude(o => o.Participacoes.Where(p => inscricaoIds.Contains(p.InscricaoId)))
                .ThenInclude(static p => p.Edicoes).ThenInclude(static e => e.Eliminacoes)
            // O filtro das participações vale para as três inclusões: o EF Core o declara uma vez só.
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Vaga)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Colocacoes)
            .SingleOrDefaultAsync(c => c.Id == calculoId && c.ProcessoSeletivoId == processoId, cancellationToken);
    }
}
