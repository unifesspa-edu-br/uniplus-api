namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Migrations;

using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

/// <summary>Guarda as mensagens de aviso ou mais graves que a preparação do banco registra.</summary>
internal sealed class AvisosRegistrados : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> _mensagens = new();

    public IReadOnlyList<string> Mensagens => [.. _mensagens];

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
        {
            _mensagens.Enqueue(formatter(state, exception));
        }
    }

    public void Dispose()
    {
    }
}
