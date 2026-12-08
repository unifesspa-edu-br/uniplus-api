namespace Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Middleware;

public static class RequestLoggingServiceCollectionExtensions
{
    public static IServiceCollection AddRequestLogging(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        Action<RequestLoggingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        ConfigurarOpcoes(services, configuration, configure);
        services.TryAddSingleton<CancelamentoPeloCliente>();
        services.AddSingleton<QueryStringMasker>();
        return services;
    }

    private static void ConfigurarOpcoes(IServiceCollection services, IConfiguration? configuration, Action<RequestLoggingOptions>? configure)
    {
        OptionsBuilder<RequestLoggingOptions> opcoes = services.AddOptions<RequestLoggingOptions>();
        IConfigurationSection? secao = configuration?.GetSection(RequestLoggingOptions.SectionName);
        if (secao is not null && secao.Exists())
        {
            opcoes.Bind(secao);
        }

        if (configure is not null)
        {
            opcoes.Configure(configure);
        }

        NormalizarEValidarOpcoes(services, opcoes);
    }

    private static void NormalizarEValidarOpcoes(IServiceCollection services, OptionsBuilder<RequestLoggingOptions> opcoes)
    {
        // O binder do IConfiguration agrega sem retirar repetidos; a lista é normalizada no próprio lugar.
        opcoes.PostConfigure(opts =>
        {
            NormalizarListaInPlace(opts.NomesParametrosSensiveis);
            NormalizarListaInPlace(opts.PrefixosSilenciados);
        });
        // ValidateOnStart: a subida falha se o appsettings retirar o mascaramento exigido pela LGPD.
        services.AddSingleton<IValidateOptions<RequestLoggingOptions>, RequestLoggingOptionsValidator>();
        opcoes.ValidateOnStart();
    }

    // Duas passadas (coleta + rewrite) evitam O(N²) de RemoveAt em single-pass.
    private static void NormalizarListaInPlace(IList<string> lista)
    {
        List<string> normalizada = lista.Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        lista.Clear();
        foreach (string item in normalizada)
        {
            lista.Add(item);
        }
    }

}
