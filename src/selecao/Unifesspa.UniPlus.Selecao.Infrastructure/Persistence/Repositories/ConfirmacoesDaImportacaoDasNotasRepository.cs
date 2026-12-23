namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConfirmacoesDaImportacaoDasNotasRepository(UniPlusDbContext context) : IConfirmacoesDaImportacaoDasNotasRepository
{
    public void Adicionar(ConfirmacaoDaImportacaoDasNotas confirmacao)
    {
        ArgumentNullException.ThrowIfNull(confirmacao);
        context.ConfirmacoesDaImportacaoDasNotas.Add(confirmacao);
    }

    public Task<ConfirmacaoDaImportacaoDasNotas?> ObterAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ConfirmacoesDaImportacaoDasNotas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<ConfirmacaoDaImportacaoDasNotas?> ObterUltimaDaEtapaAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, CancellationToken cancellationToken = default) =>
        context.ConfirmacoesDaImportacaoDasNotas.AsNoTracking()
            .Where(c => c.ProcessoSeletivoId == processoSeletivoId && c.EtapaProcessoId == etapaProcessoId)
            .OrderByDescending(c => c.ConfirmadaEm)
            .FirstOrDefaultAsync(cancellationToken);
}
