namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class ParametrosDaEntrevistaRepository(UniPlusDbContext contexto) : IParametrosDaEntrevistaRepository
{
    public Task<DefinicaoDosParametrosDaEntrevista?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken) =>
        Definicoes(processoId)
            .Where(definicao => definicao.BancaId == primeiraBancaId)
            .OrderByDescending(definicao => definicao.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<DefinicaoDosParametrosDaEntrevista?> ObterVigenteEmAsync(
        Guid processoId, Guid primeiraBancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        Definicoes(processoId)
            .Where(definicao => definicao.BancaId == primeiraBancaId && definicao.DefinidaEm <= instante)
            .OrderByDescending(definicao => definicao.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, DefinicaoDosParametrosDaEntrevista>> ListarUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken)
    {
        IQueryable<DefinicaoDosParametrosDaEntrevista> definicoes = Definicoes(processoId);
        return await definicoes
            .Where(definicao => primeirasBancas.Contains(definicao.BancaId)
                && !definicoes.Any(outra => outra.BancaId == definicao.BancaId && outra.Numero > definicao.Numero))
            .ToDictionaryAsync(static definicao => definicao.BancaId, cancellationToken).ConfigureAwait(false);
    }

    public void Adicionar(DefinicaoDosParametrosDaEntrevista definicao)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        contexto.DefinicoesDosParametrosDaEntrevista.Add(definicao);
    }

    private IQueryable<DefinicaoDosParametrosDaEntrevista> Definicoes(Guid processoId) =>
        contexto.DefinicoesDosParametrosDaEntrevista.AsNoTracking().Where(definicao => definicao.ProcessoSeletivoId == processoId);
}
