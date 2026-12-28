namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class TermoAssinadoDaBancaRepository(UniPlusDbContext contexto) : ITermoAssinadoDaBancaRepository
{
    private DbSet<TermoAssinadoDaBanca> Termos => contexto.Set<TermoAssinadoDaBanca>();

    public Task<TermoAssinadoDaBanca?> ObterAsync(Guid id, CancellationToken cancellationToken) =>
        Termos.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<TermoAssinadoDaBanca?> ObterParaMutacaoAsync(Guid id, CancellationToken cancellationToken) =>
        Termos.FromSqlInterpolated($"SELECT *, xmin FROM selecao.termos_assinados_da_banca WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<TermoAssinadoDaBanca>> ListarAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await Termos.AsNoTracking().Where(t => ids.Contains(t.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task AdicionarAsync(TermoAssinadoDaBanca termo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(termo);
        await Termos.AddAsync(termo, cancellationToken).ConfigureAwait(false);
    }

    public void Remover(TermoAssinadoDaBanca termo)
    {
        ArgumentNullException.ThrowIfNull(termo);
        Termos.Remove(termo);
    }

    public async Task<IReadOnlyList<ArquivoPendenteVencido>> ListarPendentesVencidosAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default)
    {
        List<Guid> vencidos = await Termos.AsNoTracking()
            .Where(PendenteVencido(agora))
            .OrderBy(t => t.ExpiraEm)
            .ThenBy(t => t.Id)
            .Take(limite)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. vencidos.Select(id => new ArquivoPendenteVencido(id))];
    }

    public async Task<bool> RemoverSePendenteVencidoAsync(Guid id, DateTimeOffset agora, CancellationToken cancellationToken = default) =>
        await Termos.Where(t => t.Id == id).Where(PendenteVencido(agora))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) == 1;

    private static Expression<Func<TermoAssinadoDaBanca, bool>> PendenteVencido(DateTimeOffset agora) =>
        t => t.Situacao == SituacaoDoArquivoDoCandidato.Pendente && t.ExpiraEm <= agora;
}
