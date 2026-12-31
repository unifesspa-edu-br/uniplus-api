namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Diagnostics;

/// <summary>
/// Mantém o rastreamento da chamada sem levar o contexto dele ao destino. Retira também os cabeçalhos que o OpenTelemetry
/// acrescenta por conta própria, inclusive nas chamadas não amostradas.
/// </summary>
internal sealed class PropagadorSemEnvio : DistributedContextPropagator
{
    private static readonly string[] Cabecalhos = ["traceparent", "tracestate", "baggage", "Request-Id", "Correlation-Context"];

    public override IReadOnlyCollection<string> Fields => [];

    public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
    {
        if (carrier is not HttpRequestMessage requisicao)
        {
            return;
        }

        foreach (string cabecalho in Cabecalhos)
        {
            requisicao.Headers.Remove(cabecalho);
        }
    }

    public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState) =>
        (traceId, traceState) = (null, null);

    public override IEnumerable<KeyValuePair<string, string?>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter) => null;
}
