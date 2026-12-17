namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

/// <summary>Guarda, em texto, tudo o que qualquer categoria de registro de execução escreveu, inclusive a exceção.</summary>
internal sealed class ColetorDeRegistros : ILoggerProvider
{
    internal ConcurrentQueue<string> Linhas { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Registrador(Linhas, categoryName);

    public void Dispose()
    {
    }

    private sealed class Registrador(ConcurrentQueue<string> linhas, string categoria) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            linhas.Enqueue($"{categoria} {formatter(state, exception)} {exception}");
    }
}
