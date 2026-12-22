namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using Microsoft.Extensions.Logging;

/// <summary>Guarda o nível e o texto de cada mensagem registrada.</summary>
internal sealed class RegistroDeLog<TCategoria> : ILogger<TCategoria>
{
    public List<(LogLevel Nivel, string Texto)> Mensagens { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Mensagens.Add((logLevel, formatter(state, exception)));
}
