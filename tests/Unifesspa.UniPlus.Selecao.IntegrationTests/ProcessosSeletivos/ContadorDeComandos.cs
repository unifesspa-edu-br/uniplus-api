namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>Conta os comandos enviados ao banco, as consultas e os bloqueios.</summary>
internal sealed class ContadorDeComandos : DbCommandInterceptor
{
    public int Comandos { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Comandos++;
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Comandos++;
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}
