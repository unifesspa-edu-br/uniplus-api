namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class MontagemDaInscricaoGravada(UniPlusDbContext dbContext, TraducaoDaInscricao traducao)
{
    public async Task<(Inscricao Inscricao, IReadOnlyList<PreenchimentoDoFormularioRecord> Preenchimentos)> MontarAsync(
        InscricaoRecord record, CancellationToken cancellationToken, IReadOnlyCollection<string>? codigosDeRespostaOmitidos = null)
    {
        LinhasDaInscricao linhas = await LinhasDaInscricao
            .LerInscricoesAsync(dbContext, [record.Id], cancellationToken, codigosDeRespostaOmitidos).ConfigureAwait(false);
        Inscricao inscricao = await traducao.InscricaoAsync(record, linhas, cancellationToken).ConfigureAwait(false);
        return (inscricao, linhas.Preenchimentos);
    }
}
