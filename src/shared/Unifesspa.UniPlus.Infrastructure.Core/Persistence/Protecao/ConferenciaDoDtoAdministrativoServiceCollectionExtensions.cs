namespace Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;

using System.Reflection;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

/// <summary>Registro da conferência dos DTOs administrativos na subida.</summary>
public static class ConferenciaDoDtoAdministrativoServiceCollectionExtensions
{
    /// <summary>
    /// Inclui os DTOs do projeto na conferência feita quando a aplicação sobe (ADR-0153). Cada módulo inclui o seu, e a
    /// conferência é uma só.
    /// </summary>
    public static IServiceCollection AddConferenciaDoDtoAdministrativo(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        services.AddSingleton(new AssemblyComDtoAdministrativo(assembly));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, ConferenciaDoDtoAdministrativoNaSubida>());
        return services;
    }
}
