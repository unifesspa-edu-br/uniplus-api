namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class EscolhaDaListaDeConferenciaRepository(UniPlusDbContext contexto) : IEscolhaDaListaDeConferenciaRepository
{
    public Task<EscolhaDaListaDeConferencia?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken) =>
        Escolhas()
            .Where(escolha => escolha.ProcessoSeletivoId == processoId && escolha.BancaId == primeiraBancaId)
            .OrderByDescending(escolha => escolha.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, EscolhaDaListaDeConferencia>> ObterUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(primeirasBancas);
        IQueryable<EscolhaDaListaDeConferencia> escolhas = Escolhas().Where(escolha => escolha.ProcessoSeletivoId == processoId);
        return await escolhas
            .Where(escolha => primeirasBancas.Contains(escolha.BancaId)
                && !escolhas.Any(outra => outra.BancaId == escolha.BancaId && outra.Numero > escolha.Numero))
            .ToDictionaryAsync(escolha => escolha.BancaId, cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<EscolhaDaListaDeConferencia?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        Escolhas().FirstOrDefaultAsync(escolha => escolha.Id == id, cancellationToken);

    public void Adicionar(EscolhaDaListaDeConferencia escolha)
    {
        ArgumentNullException.ThrowIfNull(escolha);
        contexto.EscolhasDaListaDeConferencia.Add(escolha);
    }

    private IQueryable<EscolhaDaListaDeConferencia> Escolhas() =>
        contexto.EscolhasDaListaDeConferencia.AsNoTracking().Include(escolha => escolha.Itens);
}
