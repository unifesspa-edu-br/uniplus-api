namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CadastroDaBancaRepository(UniPlusDbContext contexto) : ICadastroDaBancaRepository
{
    // A versão da linha no banco, a do controle de concorrência.
    private const string VersaoDaLinha = "Version";

    public Task<CadastroDaBanca?> ObterAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.CadastrosDasBancas
            .Include(cadastro => cadastro.PeriodosDeTrabalho)
            .SingleOrDefaultAsync(cadastro => cadastro.Id == bancaId && cadastro.ProcessoSeletivoId == processoId, cancellationToken);

    public RevisaoDoRegistro ObterRevisao(CadastroDaBanca cadastro)
    {
        ArgumentNullException.ThrowIfNull(cadastro);
        return new(contexto.Entry(cadastro).Property<uint>(VersaoDaLinha).CurrentValue);
    }

    public Task<IdentidadeDaBanca?> ObterBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.Set<IdentidadeDaBanca>().AsNoTracking()
            .SingleOrDefaultAsync(banca => banca.Id == bancaId && banca.ProcessoSeletivoId == processoId && banca.RetiradaNaVersao == null, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, CadastroNaRevisao>> ListarParaLeituraAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken)
    {
        var lidos = await contexto.CadastrosDasBancas.AsNoTracking()
            .Include(cadastro => cadastro.PeriodosDeTrabalho)
            .Where(cadastro => cadastro.ProcessoSeletivoId == processoId && bancas.Contains(cadastro.Id))
            .Select(cadastro => new { Cadastro = cadastro, Versao = EF.Property<uint>(cadastro, VersaoDaLinha) })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return lidos.ToDictionary(static lido => lido.Cadastro.Id, static lido => new CadastroNaRevisao(lido.Cadastro, new(lido.Versao)));
    }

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
