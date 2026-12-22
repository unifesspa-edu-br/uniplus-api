namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PreenchimentoDaConvocacaoRepository(UniPlusDbContext contexto) : IPreenchimentoDaConvocacaoRepository
{
    public async Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesAsync(
        Guid inscricaoId, CancellationToken cancellationToken) =>
        await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null)
            .Select(static p => new SituacaoDoPreenchimentoDaConvocacao(p.ConvocacaoId!.Value, p.FormularioCodigo!, p.Situacao, p.EnviadoEm))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
}
