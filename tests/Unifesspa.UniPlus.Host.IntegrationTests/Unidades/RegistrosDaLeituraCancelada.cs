namespace Unifesspa.UniPlus.Host.IntegrationTests.Unidades;

using System.Collections.Concurrent;

using Serilog.Core;
using Serilog.Events;

internal sealed class RegistrosDaLeituraCancelada : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _itens = new();

    public void Emit(LogEvent logEvent) => _itens.Enqueue(logEvent);

    public LogEvent[] DoRastro(string rastro) => [.. _itens.Where(r => Valor(r, "TraceId") is string id && id == rastro)];

    public static object? Valor(LogEvent registro, string nome) =>
        registro.Properties.TryGetValue(nome, out LogEventPropertyValue? valor) && valor is ScalarValue escalar ? escalar.Value : null;

    public static string Descrever(IEnumerable<LogEvent> registros) => string.Join(Environment.NewLine, registros.Select(Descrever));

    private static string Descrever(LogEvent registro) =>
        $"categoria={Valor(registro, "SourceContext")}; nível={registro.Level}; evento={Evento(registro)}; " +
        $"status={Valor(registro, "StatusCode")}; exceções={Tipos(registro.Exception)}";

    private static object? Evento(LogEvent registro) =>
        registro.Properties.TryGetValue("EventId", out LogEventPropertyValue? valor) && valor is StructureValue estrutura
            ? (estrutura.Properties.FirstOrDefault(p => p.Name == "Id")?.Value as ScalarValue)?.Value : null;

    private static string Tipos(Exception? excecao)
    {
        List<string> tipos = [];
        for (Exception? atual = excecao; atual is not null; atual = atual.InnerException)
        {
            tipos.Add(atual.GetType().FullName ?? atual.GetType().Name);
        }
        return string.Join(" -> ", tipos);
    }
}
