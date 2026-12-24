namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class CadastroDaBancaRepository(UniPlusDbContext contexto) : ICadastroDaBancaRepository
{
    public Task<CadastroDaBanca?> ObterAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.CadastrosDasBancas
            .Include(cadastro => cadastro.PeriodosDeTrabalho)
            .SingleOrDefaultAsync(cadastro => cadastro.Id == bancaId && cadastro.ProcessoSeletivoId == processoId, cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListarEncerradasAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        await contexto.CadastrosDasBancas.AsNoTracking()
            .Where(cadastro => cadastro.ProcessoSeletivoId == processoId && bancas.Contains(cadastro.Id) && cadastro.EncerradaEm != null)
            .Select(static cadastro => cadastro.Id)
            .ToHashSetAsync(cancellationToken).ConfigureAwait(false);

    public void Adicionar(CadastroDaBanca cadastro)
    {
        ArgumentNullException.ThrowIfNull(cadastro);
        contexto.CadastrosDasBancas.Add(cadastro);
    }

    public void Adicionar(IdentidadeDaBanca banca, CadastroDaBanca cadastro)
    {
        ArgumentNullException.ThrowIfNull(banca);
        ArgumentNullException.ThrowIfNull(cadastro);
        contexto.Set<IdentidadeDaBanca>().Add(banca);
        contexto.CadastrosDasBancas.Add(cadastro);
    }
}
