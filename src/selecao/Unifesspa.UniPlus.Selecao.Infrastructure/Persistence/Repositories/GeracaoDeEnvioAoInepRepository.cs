namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

public sealed class GeracaoDeEnvioAoInepRepository : IGeracaoDeEnvioAoInepRepository
{
    private readonly UniPlusDbContext _context;

    public GeracaoDeEnvioAoInepRepository(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task AdicionarAsync(GeracaoDeEnvioAoInep geracao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(geracao);
        await _context.GeracoesDeEnvioAoInep.AddAsync(geracao, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GeracaoDeEnvioAoInep?> ObterAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, Guid geracaoId, CancellationToken cancellationToken = default)
    {
        return await _context.GeracoesDeEnvioAoInep
            .AsNoTracking()
            .Include(g => g.InscricoesNasPartes)
            .FirstOrDefaultAsync(g => g.ProcessoSeletivoId == processoSeletivoId
                && g.EtapaProcessoId == etapaProcessoId && g.EdicaoCodigo == edicaoCodigo
                && g.Id == geracaoId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Guid?> ObterIdDoEnvioAtualAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, CancellationToken cancellationToken = default) =>
        await _context.GeracoesDeEnvioAoInep.AsNoTracking()
            .Where(g => g.ProcessoSeletivoId == processoSeletivoId && g.EtapaProcessoId == etapaProcessoId && g.EdicaoCodigo == edicaoCodigo)
            .OrderByDescending(g => EF.Property<long>(g, GeracaoDeEnvioAoInepConfiguration.OrdemDeRegistro))
            .Select(g => (Guid?)g.Id).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<GeracaoDeEnvioAoInep>> ListarAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, CancellationToken cancellationToken = default)
    {
        return await _context.GeracoesDeEnvioAoInep
            .AsNoTracking()
            .Include(g => g.InscricoesNasPartes)
            .Where(g => g.ProcessoSeletivoId == processoSeletivoId
                && g.EtapaProcessoId == etapaProcessoId
                && g.EdicaoCodigo == edicaoCodigo)
            .OrderByDescending(g => EF.Property<long>(g, GeracaoDeEnvioAoInepConfiguration.OrdemDeRegistro))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
