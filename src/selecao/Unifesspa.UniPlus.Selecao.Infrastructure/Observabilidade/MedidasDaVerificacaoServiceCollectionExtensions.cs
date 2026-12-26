namespace Unifesspa.UniPlus.Selecao.Infrastructure.Observabilidade;

using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry.Metrics;

public static class MedidasDaVerificacaoServiceCollectionExtensions
{
    public static IServiceCollection AddMedidasDaVerificacaoDosArquivos(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<MetricasDaVerificacaoDeArquivos>();
        services.AddScoped<AmostragemDosArquivosEmVerificacao>();
        services.AddHostedService<AmostragemDosArquivosEmVerificacaoHostedService>();
        services.ConfigureOpenTelemetryMeterProvider(static (sp, builder) =>
            builder.AddMeter(sp.GetRequiredService<MetricasDaVerificacaoDeArquivos>().Medidor.Name));

        return services;
    }
}
