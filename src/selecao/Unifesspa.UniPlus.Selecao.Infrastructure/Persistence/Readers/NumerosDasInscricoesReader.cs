namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

// Sem filtro de situação: a inscrição cancelada depois de convocada continua com o número que recebeu.
internal sealed class NumerosDasInscricoesReader(UniPlusDbContext context) : INumerosDasInscricoes
{
    public async Task<IReadOnlyDictionary<Guid, string>> LerAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default) =>
        await context.Set<InscricaoRecord>()
            .AsNoTracking()
            .Where(i => i.ProcessoSeletivoId == processoSeletivoId && inscricaoIds.Contains(i.Id))
            .Where(i => i.NumeroInscricao != null)
            .ToDictionaryAsync(i => i.Id, i => i.NumeroInscricao!, cancellationToken)
            .ConfigureAwait(false);
}
