namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class DuracaoDaEntrevistaRepository(UniPlusDbContext contexto) : IDuracaoDaEntrevistaRepository
{
    public Task<DefinicaoDaDuracaoDaEntrevista?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken) =>
        contexto.DuracoesDaEntrevista.AsNoTracking()
            .Where(definicao => definicao.ProcessoSeletivoId == processoId && definicao.BancaId == primeiraBancaId)
            .OrderByDescending(definicao => definicao.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public void Adicionar(DefinicaoDaDuracaoDaEntrevista definicao)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        contexto.DuracoesDaEntrevista.Add(definicao);
    }
}
