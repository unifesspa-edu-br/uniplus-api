namespace Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;

using System.Collections.Concurrent;
using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class LeiturasDaTabela(params string[] tabelas) : DbCommandInterceptor
{
    private readonly ConcurrentQueue<string> _comandos = new();
    private int _total;
    private int _totalDaEntidade;
    public IReadOnlyList<string> Comandos => _comandos.ToArray();
    public Guid IdDaEntidade { get; set; }
    public int TotalDaEntidade => Volatile.Read(ref _totalDaEntidade);
    public int Total => Volatile.Read(ref _total);
    public void Zerar()
    {
        _comandos.Clear();
        Interlocked.Exchange(ref _total, 0);
        Interlocked.Exchange(ref _totalDaEntidade, 0);
    }

    public bool Observa(string sql)
        => ClassificadorDeLeituras.Observa(sql, tabelas);

    private void Contar(DbCommand comando)
    {
        string sql = comando.CommandText;
        if (Observa(sql))
        {
            _comandos.Enqueue(sql);
            Interlocked.Increment(ref _total);
            if (comando.Parameters.Cast<DbParameter>().Any(p => p.Value is Guid id && id == IdDaEntidade))
            {
                Interlocked.Increment(ref _totalDaEntidade);
            }
        }
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Contar(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Contar(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Contar(command);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Contar(command);
        return ValueTask.FromResult(result);
    }
}
