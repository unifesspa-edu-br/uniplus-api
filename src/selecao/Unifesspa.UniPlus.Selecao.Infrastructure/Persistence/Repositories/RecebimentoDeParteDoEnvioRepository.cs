namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class RecebimentoDeParteDoEnvioRepository(UniPlusDbContext context) : IRecebimentoDeParteDoEnvioRepository
{
    public async Task<RecebimentoDeParteDoEnvio?> ObterAsync(
        Guid geracaoDeEnvioId, int numeroDaParte, Guid importacaoId, CancellationToken cancellationToken = default) =>
        await context.RecebimentosDePartesDoEnvio.AsNoTracking()
            .FirstOrDefaultAsync(r => r.GeracaoDeEnvioId == geracaoDeEnvioId && r.NumeroDaParte == numeroDaParte
                && r.ImportacaoId == importacaoId, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<RecebimentoDeParteDoEnvio>> ListarDosEnviosAsync(
        IReadOnlyCollection<Guid> geracaoDeEnvioIds, CancellationToken cancellationToken = default) =>
        await context.RecebimentosDePartesDoEnvio.AsNoTracking()
            .Where(recebimento => geracaoDeEnvioIds.Contains(recebimento.GeracaoDeEnvioId))
            .OrderBy(recebimento => recebimento.GeracaoDeEnvioId)
            .ThenBy(recebimento => recebimento.NumeroDaParte)
            .ThenBy(recebimento => recebimento.RecebidoEm)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task AdicionarAsync(RecebimentoDeParteDoEnvio recebimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        await context.RecebimentosDePartesDoEnvio.AddAsync(recebimento, cancellationToken).ConfigureAwait(false);
    }
}
