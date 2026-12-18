namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Data.Common;
using System.Diagnostics;

using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class ContadorDeComandosDoParecer : DbCommandInterceptor
{
    private readonly Lock _controle = new();
    private int _comandos;
    private long _inicio;
    private double _duracao;
    private DbTransaction? _transacao;

    internal void Reiniciar()
    {
        lock (_controle) { _comandos = 0; _inicio = 0; _duracao = 0; _transacao = null; }
    }

    internal (int Comandos, double Milissegundos) Ler()
    {
        lock (_controle) return (_comandos, _duracao);
    }

    private void Registrar(DbCommand comando)
    {
        lock (_controle)
        {
            _comandos++;
            if (_inicio == 0 && comando.CommandText.Contains("FOR NO KEY UPDATE", StringComparison.OrdinalIgnoreCase))
            { _inicio = Stopwatch.GetTimestamp(); _transacao = comando.Transaction; }
        }
    }

    internal void RegistrarCommit(DbTransaction transacao)
    {
        lock (_controle)
            if (ReferenceEquals(_transacao, transacao) && _inicio != 0)
                _duracao = Stopwatch.GetElapsedTime(_inicio).TotalMilliseconds;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { Registrar(command); return result; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    { Registrar(command); return ValueTask.FromResult(result); }
    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    { Registrar(command); return result; }
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { Registrar(command); return ValueTask.FromResult(result); }
    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    { Registrar(command); return result; }
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    { Registrar(command); return ValueTask.FromResult(result); }
}

internal sealed class ObservadorDoCommitDoParecer(ContadorDeComandosDoParecer contador) : DbTransactionInterceptor
{
    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => contador.RegistrarCommit(transaction);
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    { contador.RegistrarCommit(transaction); return Task.CompletedTask; }
}
