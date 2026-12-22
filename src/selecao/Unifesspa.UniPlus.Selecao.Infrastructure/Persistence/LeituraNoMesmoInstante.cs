namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using System.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Lê numa transação em que o Postgres mostra a todas as consultas o banco do instante da primeira.</summary>
public sealed class LeituraNoMesmoInstante(UniPlusDbContext dbContext) : ILeituraNoMesmoInstante
{
    public async Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(leitura);
        IDbContextTransaction transacao = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable descarte = transacao.ConfigureAwait(false);
        T lido = await leitura(cancellationToken).ConfigureAwait(false);
        await transacao.CommitAsync(cancellationToken).ConfigureAwait(false);
        return lido;
    }
}
