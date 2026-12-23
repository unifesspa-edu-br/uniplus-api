namespace Unifesspa.UniPlus.Ingresso.Infrastructure;

using Contracts;

using Domain.Interfaces;

using Microsoft.Extensions.DependencyInjection;

using Persistence.Repositories;

using Readers;

public static class IngressoInfrastructureRegistration
{
    /// <summary>
    /// Registra a infraestrutura do módulo Ingresso: os repositórios e os leitores que os outros módulos usam. O contexto e a unidade de trabalho vêm da
    /// persistência única do monólito.
    /// </summary>
    public static IServiceCollection AddIngressoInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IChamadaRepository, ChamadaRepository>();
        services.AddScoped<IMatriculaRepository, MatriculaRepository>();

        services.AddScoped<IConvocacaoReader, ConvocacaoReader>();
        services.AddScoped<IChamadasPublicadasReader, ChamadasPublicadasReader>();
        services.AddScoped<IChamadasDaFaseReader, ChamadasDaFaseReader>();

        return services;
    }
}
