namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

/// <summary>Guarda todo log, de qualquer categoria e nível, com a mensagem, as propriedades e a exceção.</summary>
internal sealed class LogsDaGeracao : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _registros = new();

    public string Tudo => string.Join('\n', _registros);

    public ILogger CreateLogger(string categoryName) => new Registrador(_registros);

    public void Dispose()
    {
    }

    private sealed class Registrador(ConcurrentQueue<string> registros) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Guardar(state);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            registros.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");
            Guardar(state);
        }

        private void Guardar<TState>(TState state)
        {
            foreach (KeyValuePair<string, object?> par in state as IEnumerable<KeyValuePair<string, object?>> ?? [])
            {
                registros.Enqueue($"{par.Key}={par.Value}");
            }
        }
    }
}
