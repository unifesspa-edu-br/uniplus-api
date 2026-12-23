namespace Unifesspa.UniPlus.Infrastructure.Core.Observability;

using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry.Instrumentation.Http;

/// <summary>Para as chamadas de saída que levam dado pessoal ou credencial.</summary>
public static class SemRegistroNemRastreamentoExtensions
{
    /// <summary>
    /// Desliga, só neste cliente HTTP, o registro de execução e o rastreamento das chamadas de saída. Os demais clientes
    /// seguem como estavam. O que o próprio código que usa o cliente registra continua sendo registrado.
    /// </summary>
    public static IHttpClientBuilder SemRegistroNemRastreamento(this IHttpClientBuilder cliente)
    {
        ArgumentNullException.ThrowIfNull(cliente);

        cliente.Services.IgnorarNoRastreamentoAsRequisicoesMarcadas();

        return cliente
            .RemoveAllLoggers()
            .AddHttpMessageHandler(static () => new MarcacaoSemRastreamentoHandler());
    }

    // O rastreamento das chamadas de saída é ligado em AdicionarObservabilidade e lê estas opções: as chamadas marcadas
    // como sem rastreamento não geram registro, e as demais seguem como estavam.
    internal static IServiceCollection IgnorarNoRastreamentoAsRequisicoesMarcadas(this IServiceCollection services) =>
        services.Configure<HttpClientTraceInstrumentationOptions>(static opcoes =>
            opcoes.FilterHttpRequestMessage = RequisicaoSemRastreamento.DevePermitirRastreamento);
}
