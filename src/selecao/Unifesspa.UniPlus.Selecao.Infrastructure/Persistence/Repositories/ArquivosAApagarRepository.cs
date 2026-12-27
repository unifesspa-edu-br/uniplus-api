namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

internal sealed class ArquivosAApagarRepository(UniPlusDbContext contexto) : IArquivosAApagarRepository
{
    public async Task AgendarLimpezaAsync(string objectKey, DateTimeOffset limparApos, CancellationToken cancellationToken = default) =>
        await contexto.ArquivosAApagar.AddAsync(ArquivoAApagar.Agendar(objectKey, limparApos), cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoAApagar>> ListarChavesVencidasAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default) =>
        await contexto.ArquivosAApagar
            .AsNoTracking()
            .Where(c => c.ApagarAPartirDe <= agora)
            .OrderBy(c => c.ApagarAPartirDe)
            .ThenBy(c => c.Id)
            .Take(limite)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoAApagar>> ListarDasChavesAsync(
        IReadOnlyCollection<string> chaves, CancellationToken cancellationToken = default) =>
        await contexto.ArquivosAApagar.AsNoTracking().Where(c => chaves.Contains(c.ObjectKey)).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task RemoverChaveAgendadaAsync(Guid id, CancellationToken cancellationToken = default) =>
        await contexto.ArquivosAApagar.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
}
