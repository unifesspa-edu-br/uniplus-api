namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Refit;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

/// <summary>
/// Registra a consulta do vínculo ativo na API acadêmica. Sem endereço, ou com a configuração recusada, a aplicação sobe e
/// a consulta responde que está desligada.
/// </summary>
public static class ApiAcademicaClientRegistration
{
    private const string NomeDosLimites = "api-academica-consulta";

    public static IServiceCollection AddApiAcademicaClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        RegistrarOpcoes(services);
        RegistrarClienteDoToken(services);
        RegistrarClienteDaConsulta(services);

        services.AddScoped<ConsultaDoVinculoNaApiAcademica>();
        services.TryAddSingleton<ConsultaDoVinculoDesligada>();
        services.AddScoped<IConsultaDoVinculoAtivo>(EscolherImplementacao);

        return services;
    }

    private static void RegistrarOpcoes(IServiceCollection services)
    {
        services.TryAddSingleton<ConferenciaDaApiAcademicaNaSubida>();
        services.AddSingleton<IOptions<ApiAcademicaOptions>>(
            static provedor => provedor.GetRequiredService<ConferenciaDaApiAcademicaNaSubida>());
        services.AddHostedService(static provedor => provedor.GetRequiredService<ConferenciaDaApiAcademicaNaSubida>());
    }

    // Sem repetição própria: o pedido do token corre dentro do tempo e da repetição da consulta.
    private static void RegistrarClienteDoToken(IServiceCollection services)
    {
        services.AddHttpClient(TokenDaApiAcademica.NomeDoClienteHttp, ConfigurarTempoDeEspera)
            .ConfigurePrimaryHttpMessageHandler(SemSeguirRedirecionamento)
            .SemRegistroNemRastreamento();

        services.TryAddSingleton<TokenDaApiAcademica>();
    }

    // Limites por fora e autenticação por dentro: a repetição volta a ler o token vigente. AddResilienceHandler devolve
    // outro construtor, e por isso as chamadas não são encadeadas.
    private static void RegistrarClienteDaConsulta(IServiceCollection services)
    {
        IHttpClientBuilder cliente = services.AddRefitGeneratedClient<IVinculoAcademicoApi>()
            .ConfigureHttpClient(ConfigurarEndereco)
            .ConfigurePrimaryHttpMessageHandler(SemSeguirRedirecionamento)
            .SemRegistroNemRastreamento();

        cliente.AddResilienceHandler(NomeDosLimites, LimitesDaConsultaAcademica.Configurar);
        cliente.AddHttpMessageHandler(static provedor =>
            new AutenticacaoDeServicoHandler(provedor.GetRequiredService<TokenDaApiAcademica>()));
    }

    private static void ConfigurarEndereco(IServiceProvider provedor, HttpClient cliente)
    {
        cliente.BaseAddress = new Uri(LerOpcoes(provedor).BaseUrl, UriKind.Absolute);
        ConfigurarTempoDeEspera(provedor, cliente);
    }

    // Com folga sobre o tempo total, para que quem encerre a consulta sejam os limites dela.
    private static void ConfigurarTempoDeEspera(IServiceProvider provedor, HttpClient cliente) =>
        cliente.Timeout = TimeSpan.FromSeconds(LerOpcoes(provedor).TimeoutTotalEmSegundos * 2);

    private static HttpClientHandler SemSeguirRedirecionamento() => new() { AllowAutoRedirect = false };

    private static IConsultaDoVinculoAtivo EscolherImplementacao(IServiceProvider provedor) =>
        LerOpcoes(provedor).EstaHabilitada
            ? provedor.GetRequiredService<ConsultaDoVinculoNaApiAcademica>()
            : provedor.GetRequiredService<ConsultaDoVinculoDesligada>();

    private static ApiAcademicaOptions LerOpcoes(IServiceProvider provedor) =>
        provedor.GetRequiredService<IOptions<ApiAcademicaOptions>>().Value;
}
