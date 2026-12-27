namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

internal sealed class PrazosDaManifestacaoDeInteresseRepository(UniPlusDbContext context) : IPrazosDaManifestacaoDeInteresseRepository
{
    public Task<PrazoDaManifestacaoDeInteresse?> ObterVigenteAsync(
        Guid processoSeletivoId, NumeroDaChamada numeroDaChamada, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(numeroDaChamada);
        return Vigentes(processoSeletivoId).SingleOrDefaultAsync(p => p.NumeroDaChamada == numeroDaChamada, cancellationToken);
    }

    public async Task<IReadOnlyList<PrazoDaManifestacaoDeInteresse>> ListarVigentesAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        await Vigentes(processoSeletivoId).OrderBy(p => p.NumeroDaChamada).ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Adicionar(PrazoDaManifestacaoDeInteresse prazo)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        context.PrazosDaManifestacaoDeInteresse.Add(prazo);
    }

    private IQueryable<PrazoDaManifestacaoDeInteresse> Vigentes(Guid processoSeletivoId)
    {
        DbSet<PrazoDaManifestacaoDeInteresse> prazos = context.PrazosDaManifestacaoDeInteresse;
        return prazos.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoSeletivoId && !prazos.Any(outro => outro.SubstituiId == p.Id));
    }
}
