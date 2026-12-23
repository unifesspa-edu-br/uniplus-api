namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

/// <summary>Uma mensagem do registro de execução, com a exceção em texto.</summary>
internal sealed record MensagemRegistrada(LogLevel Nivel, string Categoria, string Texto);

/// <summary>Guarda tudo o que qualquer categoria registrou, em qualquer nível.</summary>
internal sealed class ColetorDeRegistros : ILoggerProvider
{
    public ConcurrentQueue<MensagemRegistrada> Mensagens { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Registrador(Mensagens, categoryName);

    public void Dispose()
    {
    }

    private sealed class Registrador(ConcurrentQueue<MensagemRegistrada> mensagens, string categoria) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            mensagens.Enqueue(new MensagemRegistrada(logLevel, categoria, $"{formatter(state, exception)} {exception}".Trim()));
    }
}
