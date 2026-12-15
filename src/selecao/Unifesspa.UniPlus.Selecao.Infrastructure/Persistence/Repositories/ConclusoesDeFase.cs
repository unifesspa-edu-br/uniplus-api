namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ConclusoesDeFase(UniPlusDbContext contexto) : IConclusoesDeFase
{
    public async Task<ConclusaoDeFase?> ObterAsync(Guid inscricaoId, ChaveLocal faseChave, CancellationToken cancellationToken = default) =>
        await contexto.ConclusoesDeFase.AsNoTracking().Where(DaInscricaoNaFase(inscricaoId, faseChave))
            .Select(c => new ConclusaoDeFase(c.VersaoConfiguracaoId, c.ConcluidaEm, c.Origem))
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public async Task AdicionarSeAusenteAsync(Guid inscricaoId, ChaveLocal faseChave, ConclusaoDeFase conclusao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(conclusao);
        if (await JaExisteConclusaoDaInscricaoNaFaseAsync(inscricaoId, faseChave, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        contexto.ConclusoesDeFase.Add(new ConclusaoDeFaseRecord
        {
            InscricaoId = inscricaoId,
            FaseChave = faseChave,
            VersaoConfiguracaoId = conclusao.VersaoConfiguracaoId,
            ConcluidaEm = conclusao.ConcluidaEm,
            Origem = conclusao.Origem
        });
    }

    private static Expression<Func<ConclusaoDeFaseRecord, bool>> DaInscricaoNaFase(Guid inscricaoId, ChaveLocal faseChave) =>
        c => c.InscricaoId == inscricaoId && c.FaseChave == faseChave;

    private async Task<bool> JaExisteConclusaoDaInscricaoNaFaseAsync(Guid inscricaoId, ChaveLocal faseChave, CancellationToken cancellationToken)
    {
        Expression<Func<ConclusaoDeFaseRecord, bool>> expressao = DaInscricaoNaFase(inscricaoId, faseChave);
        return contexto.ConclusoesDeFase.Local.Any(expressao.Compile())
            || await contexto.ConclusoesDeFase.AnyAsync(expressao, cancellationToken).ConfigureAwait(false);
    }
}
