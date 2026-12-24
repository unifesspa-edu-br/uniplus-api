namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class DuracaoDaEntrevistaRepository(UniPlusDbContext contexto) : IDuracaoDaEntrevistaRepository
{
    public Task<DefinicaoDaDuracaoDaEntrevista?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken) =>
        Definicoes(processoId)
            .Where(definicao => definicao.BancaId == primeiraBancaId)
            .OrderByDescending(definicao => definicao.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, DefinicaoDaDuracaoDaEntrevista>> ListarUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken)
    {
        IQueryable<DefinicaoDaDuracaoDaEntrevista> definicoes = Definicoes(processoId);
        return await definicoes
            .Where(definicao => primeirasBancas.Contains(definicao.BancaId)
                && !definicoes.Any(outra => outra.BancaId == definicao.BancaId && outra.Numero > definicao.Numero))
            .ToDictionaryAsync(static definicao => definicao.BancaId, cancellationToken).ConfigureAwait(false);
    }

    public void Adicionar(DefinicaoDaDuracaoDaEntrevista definicao)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        contexto.DuracoesDaEntrevista.Add(definicao);
    }

    private IQueryable<DefinicaoDaDuracaoDaEntrevista> Definicoes(Guid processoId) =>
        contexto.DuracoesDaEntrevista.AsNoTracking().Where(definicao => definicao.ProcessoSeletivoId == processoId);
}
