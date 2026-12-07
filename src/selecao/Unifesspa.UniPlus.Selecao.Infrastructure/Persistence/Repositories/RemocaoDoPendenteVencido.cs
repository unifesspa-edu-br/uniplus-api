namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

internal static class RemocaoDoPendenteVencido
{
    public static async Task<bool> ExecutarAsync(
        DatabaseFacade banco, Func<CancellationToken, Task<int>> removerRegistro, CancellationToken cancellationToken)
    {
        IDbContextTransaction transacao = await banco.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transacao.ConfigureAwait(false))
        {
            if (await removerRegistro(cancellationToken).ConfigureAwait(false) != 1) return false;
            await transacao.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }
}
