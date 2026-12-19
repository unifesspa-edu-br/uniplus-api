namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class ContadorDeComandosDaConsulta : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
{
    private readonly Guid _contexto;
    private readonly IDisposable _listeners;
    private IDisposable? _eventos;
    private int _quantidade;

    public ContadorDeComandosDaConsulta(Guid contexto)
    {
        _contexto = contexto;
        _listeners = DiagnosticListener.AllListeners.Subscribe(this);
    }

    public int Quantidade => Volatile.Read(ref _quantidade);

    public void OnNext(DiagnosticListener listener)
    {
        if (listener.Name == DbLoggerCategory.Name) _eventos = listener.Subscribe(this);
    }

    public void OnNext(KeyValuePair<string, object?> evento)
    {
        if (evento.Key == "Microsoft.EntityFrameworkCore.Database.Command.CommandExecuting" &&
            evento.Value is CommandEventData { Context: not null } dados && dados.Context.ContextId.InstanceId == _contexto)
            Interlocked.Increment(ref _quantidade);
    }

    public void OnError(Exception error) { }
    public void OnCompleted() { }

    public void Dispose()
    {
        _eventos?.Dispose();
        _listeners.Dispose();
    }
}
