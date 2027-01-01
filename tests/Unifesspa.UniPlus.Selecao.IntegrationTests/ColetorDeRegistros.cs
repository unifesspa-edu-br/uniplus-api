namespace Unifesspa.UniPlus.Selecao.IntegrationTests;

using System.Collections.Concurrent;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

/// <summary>Guarda os registros de log do host de teste, para conferir o nível do que a requisição deixou.</summary>
internal sealed class ColetorDeRegistros : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _registros = new();

    /// <summary>Quantos registros já chegaram, para marcar o que veio antes da requisição.</summary>
    internal int Quantidade => _registros.Count;

    /// <summary>O factory de log que entrega os registros a este coletor, no lugar do factory do host.</summary>
    internal ILoggerFactory CriarFactory()
    {
        Logger logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(this).CreateLogger();
        return new SerilogLoggerFactory(logger, dispose: true);
    }

    /// <summary>Garante que nenhum registro de erro chegou depois da marca: a recusa esperada não pode virar erro no log.</summary>
    internal void ConferirSemErroDepoisDe(int marca)
    {
        DepoisDe(marca).Where(registro => registro.Level >= LogEventLevel.Error).Should()
            .BeEmpty("a requisição não deve deixar registro de erro no log");
    }

    private IReadOnlyList<LogEvent> DepoisDe(int marca) => [.. _registros.Skip(marca)];

    public void Emit(LogEvent registro) => _registros.Enqueue(registro);
}
