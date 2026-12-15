namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class ContadorDeConsultas : DbCommandInterceptor
{
    public int Consultas { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Consultas++;
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
