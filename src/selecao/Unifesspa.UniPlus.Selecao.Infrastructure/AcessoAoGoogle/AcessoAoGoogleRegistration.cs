namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Diagnostics;
using System.Net;

using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Registra o acesso ao Google sem chave guardada. Desligado por padrão: a aplicação sobe sem nenhuma opção informada.
/// </summary>
internal static class AcessoAoGoogleRegistration
{
    private const int LimiteDaRespostaEmBytes = 64 * 1024;

    private static readonly TimeSpan TempoLimiteDeCadaChamada = TimeSpan.FromSeconds(10);

    public static IServiceCollection AddAcessoAoGoogle(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        RegistrarConfiguracaoESituacao(services);
        RegistrarClienteHttp(services);
        RegistrarAcesso(services);

        return services;
    }

    private static void RegistrarConfiguracaoESituacao(IServiceCollection services)
    {
        services.AddSingleton<ConfiguracaoDoAcessoAoGoogle>();
        services.AddSingleton<IIntegracaoDasSalas>(static sp => sp.GetRequiredService<ConfiguracaoDoAcessoAoGoogle>());
        services.AddHostedService<ConferenciaDoAcessoAoGoogleNaSubida>();
        services.AddSingleton<MetricasDoAcessoAoGoogle>();
        services.ConfigureOpenTelemetryMeterProvider(static (sp, builder) =>
            builder.AddMeter(sp.GetRequiredService<MetricasDoAcessoAoGoogle>().Medidor.Name));
        services.ConfigureOpenTelemetryTracerProvider(static tracing =>
            tracing.AddSource(RastreamentoDoAcessoAoGoogle.NomeDaFonte));
    }

    // O propagador nulo impede o envio de identificadores de rastreamento ao Google.
    private static void RegistrarClienteHttp(IServiceCollection services) =>
        services.AddHttpClient(ChamadaAoGoogle.NomeDoClienteHttp, static cliente =>
            {
                cliente.Timeout = TempoLimiteDeCadaChamada;
                cliente.MaxResponseContentBufferSize = LimiteDaRespostaEmBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(static services => CriarManipulador(services, propagador: null))
            .RedactLoggedHeaders(static _ => true)
            // Os spans internos registram a etapa e o desfecho sem a URI nem o corpo da troca.
            .SemRegistroNemRastreamento();

    /// <param name="services">De onde sai o endereço do proxy.</param>
    /// <param name="propagador">O que leva o contexto do rastro à chamada; nulo desliga também o rastreamento dela.</param>
    internal static AutorizacaoNoEnvio CriarManipulador(IServiceProvider services, DistributedContextPropagator? propagador)
    {
        Uri? proxy = services.GetRequiredService<ConfiguracaoDoAcessoAoGoogle>().EnderecoDoProxy;
        return new AutorizacaoNoEnvio(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ActivityHeadersPropagator = propagador,
            UseProxy = proxy is not null,
            Proxy = proxy is null ? null : new WebProxy(proxy),
        });
    }

    private static void RegistrarAcesso(IServiceCollection services)
    {
        services.AddSingleton<ChamadaAoGoogle>();
        services.AddSingleton<TrocaDoTokenDoPod>();
        services.AddSingleton<AssinaturaPelaContaDeServico>();
        services.AddSingleton<TrocaDaAssinaturaPeloTokenDeAcesso>();
        services.AddSingleton<AcessoAoGooglePelaFederacao>();
        services.AddSingleton<AcessoAoGoogleDesligado>();
        services.AddSingleton<IAcessoAoGoogle>(static sp =>
            sp.GetRequiredService<ConfiguracaoDoAcessoAoGoogle>().Ligada
                ? sp.GetRequiredService<AcessoAoGooglePelaFederacao>()
                : sp.GetRequiredService<AcessoAoGoogleDesligado>());
    }
}
