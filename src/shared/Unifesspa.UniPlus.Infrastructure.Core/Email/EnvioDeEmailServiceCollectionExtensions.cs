namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using OpenTelemetry.Metrics;

using Unifesspa.UniPlus.Application.Abstractions.Email;

using Wolverine;
using Wolverine.Postgresql;
using Wolverine.Runtime;

public static class EnvioDeEmailServiceCollectionExtensions
{
    /// <summary>
    /// Fila PostgreSQL durável dos pedidos de e-mail: o envelope entra no outbox na mesma
    /// transação de quem o publicou (ADR-0004), então a mensagem sobrevive a queda do relay e do
    /// processo. Fila local do Wolverine não serve: é em memória.
    /// </summary>
    public const string FilaDeEnvio = "email-envio";

    /// <summary>
    /// A fila das finalidades de prazo curto. É declarada sempre, para a tabela nascer na aplicação das
    /// migrations mesmo sem nenhuma finalidade em uso.
    /// </summary>
    public const string FilaDePrazoCurto = "email-codigo";

    /// <summary>A connection string do banco do outbox, onde a fila e as mortas são lidas.</summary>
    public const string ConexaoDoOutbox = "UniPlusDb";

    /// <summary>
    /// Registra o transporte SMTP e valida <c>Email:Smtp</c> na subida: sem relay configurado a
    /// API não sobe, em vez de aceitar pedidos que nunca chegarão ao servidor de e-mail da universidade.
    /// </summary>
    public static IServiceCollection AddEnvioDeEmail(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton<CatalogoDeFinalidadesDeEmail>();
        services.AddHostedService<ConferenciaDasFinalidadesDeEmailNaSubida>();
        AddTransporteSmtp(services, configuration);
        services.TryAddSingleton<IRepositorioDosPedidosDeEmail>(sp => new RepositorioDosPedidosDeEmail(
            configuration.GetConnectionString(ConexaoDoOutbox) ?? throw new InvalidOperationException("Connection string do banco não configurada."),
            sp.GetRequiredService<IOptions<EmailSmtpOptions>>(), sp.GetRequiredService<TimeProvider>()));
        AddRegistroDePedidosDeEmail(services, configuration);
        AddServicosDeFundo(services);

        return services;
    }

    private static void AddTransporteSmtp(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EmailSmtpOptions>()
            .Bind(configuration.GetSection(EmailSmtpOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EmailSmtpOptions>, EmailSmtpOptionsValidator>());
        services.TryAddSingleton<ITransporteDeEmail, SmtpTransporteDeEmail>();
        services.TryAddSingleton<ControleDeEnviosDeEmail>();
    }

    private static void AddRegistroDePedidosDeEmail(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddScoped<IRegistroDePedidosDeEmail, RegistroDePedidosDeEmail>();
        services.TryAddScoped<IRegistroDeAceiteIncertoDeEmail, RegistroDePedidosDeEmail>();
        services.AddOptions<EmailEntregaOptions>()
            .Bind(configuration.GetSection(EmailEntregaOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EmailEntregaOptions>, EmailEntregaOptionsValidator>());
    }

    // A fila e as mortas vivem no banco do outbox: o retrato lê dele, e o medidor entra no pipeline de métricas.
    private static void AddServicosDeFundo(IServiceCollection services)
    {
        services.AddHostedService<LimpezaDosPedidosDeEmail>();
        services.AddSingleton<MetricasDaFilaDeEmail>();
        services.AddSingleton(sp => new LeituraDaFilaDeEmail(
            sp.GetRequiredService<IConfiguration>().GetConnectionString(ConexaoDoOutbox)
                ?? throw new InvalidOperationException($"Connection string '{ConexaoDoOutbox}' não configurada."),
            TabelasDoEnvioDeEmail.Do(sp.GetRequiredService<IWolverineRuntime>())));
        services.AddSingleton<AmostragemDaFilaDeEmail>();
        services.AddHostedService<AmostragemDaFilaDeEmailHostedService>();

        // O medidor nasce antes do provedor de métricas: a série dos instantes existe desde a primeira coleta.
        services.ConfigureOpenTelemetryMeterProvider(static (sp, builder) =>
            builder.AddMeter(sp.GetRequiredService<MetricasDaFilaDeEmail>().Medidor.Name));
    }

    /// <summary>
    /// Roteia <see cref="EntregarEmail"/> para a fila durável e a consome neste processo, com o teto de envios simultâneos
    /// de <c>Email:Smtp:EnviosSimultaneos</c>. O roteamento roda antes da validação das opções; por isso o teto é
    /// validado aqui também, e um valor inválido impede a subida em vez de chegar ao Wolverine.
    /// </summary>
    public static void ConfigurarRoutingDeEmail(WolverineOptions opts, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(opts);
        ArgumentNullException.ThrowIfNull(configuration);

        // Descoberta explícita: os tratadores só podem existir nos
        // hosts que registram o transporte (AddEnvioDeEmail).
        opts.Discovery.IncludeType<EntregaDeEmail>();
        opts.Discovery.IncludeType<ConversaoDoPedidoAntigoDeEmail>();
        opts.PublishMessage<EntregarEmail>().ToPostgresqlQueue(FilaDeEnvio);
        int total = EnviosSimultaneos(configuration);
        int reservados = total > EmailSmtpOptions.EnviosDePrazoCurto ? EmailSmtpOptions.EnviosDePrazoCurto : 0;
        opts.ListenToPostgresqlQueue(FilaDeEnvio).MaximumParallelMessages(total - reservados);
        opts.ListenToPostgresqlQueue(FilaDePrazoCurto).MaximumParallelMessages(Math.Max(1, reservados));
        opts.Policies.Add<TransacaoDaConversaoDoPedidoAntigo>();
    }

    internal static int EnviosSimultaneos(IConfiguration configuration)
    {
        EmailSmtpOptions opcoes = configuration.GetSection(EmailSmtpOptions.SectionName).Get<EmailSmtpOptions>() ?? new();
        List<string> falhas = [];
        EmailSmtpOptionsValidator.ValidarEnviosSimultaneos(opcoes.EnviosSimultaneos, falhas);

        return falhas.Count == 0
            ? opcoes.EnviosSimultaneos
            : throw new OptionsValidationException(EmailSmtpOptions.SectionName, typeof(EmailSmtpOptions), falhas);
    }
}
