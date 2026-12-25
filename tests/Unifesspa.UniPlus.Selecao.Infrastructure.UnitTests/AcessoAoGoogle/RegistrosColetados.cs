namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using Microsoft.Extensions.Logging;

/// <summary>Guarda o que foi para o registro de execução, com a categoria de quem registrou.</summary>
internal sealed class RegistrosColetados : ILoggerProvider
{
    private readonly List<Registro> _registros = [];

    public IReadOnlyList<Registro> Todos => _registros;

    public string Texto => string.Join('\n', _registros.Select(static registro => registro.Mensagem));

    public ILogger CreateLogger(string categoryName) => new Coletor(categoryName, _registros);

    public void Dispose()
    {
    }

    internal sealed record Registro(string Categoria, LogLevel Nivel, string Mensagem);

    private sealed class Coletor(string categoria, List<Registro> registros) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            registros.Add(new Registro(categoria, logLevel, $"{formatter(state, exception)}{exception}"));
    }
}
