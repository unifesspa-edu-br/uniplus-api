namespace Unifesspa.UniPlus.Infrastructure.Core.Logging;

using Serilog.Core;
using Serilog.Events;

using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

internal sealed class MarcacaoDoErroDeCancelamento(CancelamentoPeloCliente cancelamento, CancellationToken tokenDoPedido) : ILogEventEnricher
{
    internal const string Propriedade = "ErroDeCancelamentoPeloCliente";

    internal static bool EstaMarcado(LogEvent evento) =>
        evento.Properties.TryGetValue(Propriedade, out LogEventPropertyValue? valor) &&
        valor is ScalarValue { Value: true };

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (logEvent.Level == LogEventLevel.Error && logEvent.Exception is not null &&
            cancelamento.Causou(logEvent.Exception, tokenDoPedido))
        {
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty(Propriedade, true));
        }
    }
}
