namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

using Polly;

/// <summary>
/// Os limites da consulta, de fora para dentro: tempo total, uma repetição, interrupção temporária e tempo por tentativa.
/// </summary>
internal static class LimitesDaConsultaAcademica
{
    private static readonly TimeSpan EsperaAntesDeRepetir = TimeSpan.FromMilliseconds(200);

    public static void Configurar(ResiliencePipelineBuilder<HttpResponseMessage> construtor, ResilienceHandlerContext contexto)
    {
        ApiAcademicaOptions opcoes = contexto.ServiceProvider.GetRequiredService<IOptions<ApiAcademicaOptions>>().Value;

        construtor.TimeProvider = contexto.ServiceProvider.GetRequiredService<TimeProvider>();
        construtor
            .AddTimeout(TimeSpan.FromSeconds(opcoes.TimeoutTotalEmSegundos))
            .AddRetry(UmaRepeticao())
            .AddCircuitBreaker(InterrupcaoTemporaria())
            .AddTimeout(TimeSpan.FromSeconds(opcoes.TimeoutPorTentativaEmSegundos));
    }

    // O padrão da biblioteca também repetiria o tempo esgotado, o que dobraria a espera de quem está na tela, e
    // obedeceria à espera pedida pela resposta, que pode passar do tempo total.
    private static HttpRetryStrategyOptions UmaRepeticao() => new()
    {
        MaxRetryAttempts = 1,
        Delay = EsperaAntesDeRepetir,
        BackoffType = DelayBackoffType.Constant,
        UseJitter = false,
        ShouldRetryAfterHeader = false,
        ShouldHandle = static tentativa => ValueTask.FromResult(
            tentativa.Outcome.Exception is HttpRequestException
            || tentativa.Outcome.Result?.StatusCode is HttpStatusCode.InternalServerError
                or HttpStatusCode.BadGateway
                or HttpStatusCode.ServiceUnavailable),
    };

    // Com metade das chamadas falhando, responde na hora por 15 segundos em vez de fazer cada pessoa esperar. O que conta
    // como falha é o padrão da biblioteca: rede, tempo esgotado e 5xx contam; 401 e 403, não.
    private static HttpCircuitBreakerStrategyOptions InterrupcaoTemporaria() => new()
    {
        FailureRatio = 0.5,
        MinimumThroughput = 10,
        SamplingDuration = TimeSpan.FromSeconds(30),
        BreakDuration = TimeSpan.FromSeconds(15),
    };
}
