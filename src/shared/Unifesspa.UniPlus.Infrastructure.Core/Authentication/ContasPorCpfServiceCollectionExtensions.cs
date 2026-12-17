namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using OpenTelemetry.Instrumentation.Http;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;

public static class ContasPorCpfServiceCollectionExtensions
{
    /// <summary>
    /// Registra a consulta de conta pelo CPF no Keycloak. Sem <c>ContasPorCpf:BaseUrl</c>, a consulta fica desligada e
    /// responde com <see cref="ContasIndisponiveisException"/>; com ela, todas as opções são conferidas na subida.
    /// </summary>
    public static IServiceCollection AddContasPorCpf(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddEmissorDasContas();
        RegistrarOpcoes(services);
        RegistrarClientesHttp(services);
        RegistrarExclusaoDoRastreamento(services);
        services.TryAddSingleton<TokenDeServicoDasContas>();
        services.TryAddSingleton<ContasPorCpfNoKeycloak>();
        services.TryAddSingleton<ContasPorCpfDesligada>();
        services.TryAddSingleton<IContasPorCpf>(EscolherImplementacao);

        return services;
    }

    private static void RegistrarOpcoes(IServiceCollection services)
    {
        services.AddOptions<ContasPorCpfOptions>()
            .BindConfiguration(ContasPorCpfOptions.SectionName)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ContasPorCpfOptions>, ContasPorCpfOptionsValidator>());
    }

    // Sem registro de saída: o corpo da consulta leva o CPF e o do token leva o segredo. O rastreamento é desligado
    // por requisição (RequisicaoSemRastreamento). Sem seguir redirecionamento: o destino é configurado, não descoberto.
    private static void RegistrarClientesHttp(IServiceCollection services)
    {
        services.AddHttpClient(ContasPorCpfNoKeycloak.NomeDoClienteHttp, ConfigurarClienteDaConsulta)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(SemSeguirRedirecionamento);

        services.AddHttpClient(TokenDeServicoDasContas.NomeDoClienteHttp, ConfigurarClienteDoToken)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(SemSeguirRedirecionamento);
    }

    // O rastreamento das chamadas de saída é ligado em AdicionarObservabilidade e lê estas opções: as chamadas marcadas
    // como sem rastreamento não geram registro, e as demais seguem como estavam.
    private static void RegistrarExclusaoDoRastreamento(IServiceCollection services) =>
        services.Configure<HttpClientTraceInstrumentationOptions>(static opcoes =>
            opcoes.FilterHttpRequestMessage = RequisicaoSemRastreamento.DevePermitirRastreamento);

    private static void ConfigurarClienteDaConsulta(IServiceProvider provedor, HttpClient cliente)
    {
        ContasPorCpfOptions opcoes = provedor.GetRequiredService<IOptions<ContasPorCpfOptions>>().Value;
        ConfigurarTempoDeEspera(cliente, opcoes);
        if (opcoes.EstaHabilitada)
        {
            cliente.BaseAddress = new Uri(opcoes.BaseUrl, UriKind.Absolute);
        }
    }

    private static void ConfigurarClienteDoToken(IServiceProvider provedor, HttpClient cliente) =>
        ConfigurarTempoDeEspera(cliente, provedor.GetRequiredService<IOptions<ContasPorCpfOptions>>().Value);

    private static void ConfigurarTempoDeEspera(HttpClient cliente, ContasPorCpfOptions opcoes)
    {
        if (opcoes.TempoMaximoDeEsperaEmSegundos > 0)
        {
            cliente.Timeout = TimeSpan.FromSeconds(opcoes.TempoMaximoDeEsperaEmSegundos);
        }
    }

    private static HttpMessageHandler SemSeguirRedirecionamento() =>
        new HttpClientHandler { AllowAutoRedirect = false };

    private static IContasPorCpf EscolherImplementacao(IServiceProvider provedor) =>
        provedor.GetRequiredService<IOptions<ContasPorCpfOptions>>().Value.EstaHabilitada
            ? provedor.GetRequiredService<ContasPorCpfNoKeycloak>()
            : provedor.GetRequiredService<ContasPorCpfDesligada>();
}
