namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class MontagemDaInscricaoGravada(UniPlusDbContext dbContext, TraducaoDaInscricao traducao)
{
    public async Task<List<Inscricao>> MontarAsync(List<InscricaoRecord> records, CancellationToken cancellationToken)
    {
        LinhasDaInscricao linhas = await LinhasDaInscricao
            .LerInscricoesAsync(dbContext, [.. records.Select(static r => r.Id)], cancellationToken)
            .ConfigureAwait(false);

        List<Inscricao> inscricoes = new(records.Count);
        foreach (InscricaoRecord record in records)
        {
            inscricoes.Add(await traducao.InscricaoAsync(record, linhas.Da(record.Id), cancellationToken).ConfigureAwait(false));
        }

        return inscricoes;
    }
}
