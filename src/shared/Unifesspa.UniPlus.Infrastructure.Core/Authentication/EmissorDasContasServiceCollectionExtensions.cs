namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

public static class EmissorDasContasServiceCollectionExtensions
{
    public static IServiceCollection AddEmissorDasContas(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IEmissorDasContas, EmissorDasContas>();
        return services;
    }
}
