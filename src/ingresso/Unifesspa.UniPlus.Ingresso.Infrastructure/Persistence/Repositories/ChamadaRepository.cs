namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence.Repositories;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class ChamadaRepository : IChamadaRepository
{
    private readonly UniPlusDbContext _context;
    private readonly TimeProvider _timeProvider;

    public ChamadaRepository(UniPlusDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<Chamada?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Chamadas
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Chamada>> ObterTodosAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Chamadas
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AdicionarAsync(Chamada entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        await _context.Chamadas.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public void Atualizar(Chamada entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _context.Chamadas.Update(entity);
    }

    public void Remover(Chamada entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.MarkAsDeleted("system", _timeProvider.GetUtcNow());
    }

    public Task<bool> ExisteNumeroAsync(
        Guid processoSeletivoId, ChaveLocal faseChave, int numero, CancellationToken cancellationToken = default) =>
        _context.Chamadas
            .IgnoreQueryFilters()
            .AnyAsync(
                c => c.ProcessoSeletivoId == processoSeletivoId && c.FaseChave == faseChave && c.Numero == numero,
                cancellationToken);

    public Task<Chamada?> ObterDaFaseAsync(
        Guid id, Guid processoSeletivoId, ChaveLocal faseChave, CancellationToken cancellationToken = default) =>
        _context.Chamadas.FirstOrDefaultAsync(
            c => c.Id == id && c.ProcessoSeletivoId == processoSeletivoId && c.FaseChave == faseChave,
            cancellationToken);

    public async Task AdicionarProrrogacaoAsync(
        ProrrogacaoDaChamada prorrogacao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prorrogacao);
        await _context.ProrrogacoesDaChamada.AddAsync(prorrogacao, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Chamada?> ObterComConvocacoesAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Chamadas
            .Include(c => c.Convocacoes)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }
}
