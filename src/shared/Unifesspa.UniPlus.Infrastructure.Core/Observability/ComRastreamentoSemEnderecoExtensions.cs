namespace Unifesspa.UniPlus.Infrastructure.Core.Observability;

using System.Diagnostics;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using OpenTelemetry.Instrumentation.Http;

/// <summary>Protege o endereço das chamadas sem desligar seu rastreamento.</summary>
public static class ComRastreamentoSemEnderecoExtensions
{
    /// <summary>Remove os registros HTTP e protege o endereço no rastreamento deste cliente.</summary>
    public static IHttpClientBuilder ComRastreamentoSemEndereco(this IHttpClientBuilder cliente)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        cliente.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<HttpClientTraceInstrumentationOptions>, ConfiguracaoDoRastroSemEndereco>());
        return cliente.RemoveAllLoggers().AddHttpMessageHandler(static () => new MarcacaoDoRastroSemEnderecoHandler());
    }
}

internal sealed class MarcacaoDoRastroSemEnderecoHandler : DelegatingHandler
{
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RastroSemEndereco.Marcar(request);
        return base.Send(request, cancellationToken);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RastroSemEndereco.Marcar(request);
        return base.SendAsync(request, cancellationToken);
    }
}

internal sealed class ConfiguracaoDoRastroSemEndereco : IConfigureOptions<HttpClientTraceInstrumentationOptions>
{
    public void Configure(HttpClientTraceInstrumentationOptions options)
    {
        ConfigurarRequisicao(options);
        ConfigurarResposta(options);
        ConfigurarExcecao(options);
    }

    private static void ConfigurarRequisicao(HttpClientTraceInstrumentationOptions options)
    {
        Action<Activity, HttpRequestMessage>? requisicaoAnterior = options.EnrichWithHttpRequestMessage;
        options.EnrichWithHttpRequestMessage = (atividade, requisicao) =>
        {
            requisicaoAnterior?.Invoke(atividade, requisicao);
            RastroSemEndereco.ProtegerRequisicao(atividade, requisicao);
        };
    }

    private static void ConfigurarResposta(HttpClientTraceInstrumentationOptions options)
    {
        Action<Activity, HttpResponseMessage>? respostaAnterior = options.EnrichWithHttpResponseMessage;
        options.EnrichWithHttpResponseMessage = (atividade, resposta) =>
        {
            respostaAnterior?.Invoke(atividade, resposta);
            RastroSemEndereco.ProtegerResposta(atividade, resposta);
        };
    }

    private static void ConfigurarExcecao(HttpClientTraceInstrumentationOptions options)
    {
        Action<Activity, Exception>? excecaoAnterior = options.EnrichWithException;
        options.EnrichWithException = (atividade, excecao) =>
        {
            excecaoAnterior?.Invoke(atividade, excecao);
            RastroSemEndereco.ProtegerExcecao(atividade);
        };
    }
}
