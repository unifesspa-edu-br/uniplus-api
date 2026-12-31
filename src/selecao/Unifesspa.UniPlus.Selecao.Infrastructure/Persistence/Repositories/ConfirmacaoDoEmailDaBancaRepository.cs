namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

internal sealed class ConfirmacaoDoEmailDaBancaRepository(UniPlusDbContext contexto)
    : IConfirmacaoDoEmailDaBancaRepository
{
    public async Task<IReadOnlyList<ConfirmacaoDoEmailDaBanca>> ListarDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacoes, CancellationToken cancellationToken) =>
        await contexto.Set<ConfirmacaoDoEmailDaBanca>().AsNoTracking()
            .Where(c => convocacoes.Contains(c.ConvocacaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ConfirmacaoDoEmailDaBanca>> ListarDaConvocacaoAsync(
        Guid convocacaoId, CancellationToken cancellationToken = default) =>
        await contexto.Set<ConfirmacaoDoEmailDaBanca>()
            .Where(c => c.ConvocacaoId == convocacaoId)
            .OrderBy(c => c.Numero)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task AdicionarAsync(ConfirmacaoDoEmailDaBanca confirmacao, CancellationToken cancellationToken = default) =>
        await contexto.Set<ConfirmacaoDoEmailDaBanca>().AddAsync(confirmacao, cancellationToken).ConfigureAwait(false);

    public Task<int> ApagarResumosVencidosAsync(DateTimeOffset agora, CancellationToken cancellationToken = default) =>
        contexto.Set<ConfirmacaoDoEmailDaBanca>()
            .Where(c => c.CodigoResumo != null && c.VenceEm <= agora)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.CodigoResumo, (byte[]?)null), cancellationToken);
}
