namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using System.Collections.Concurrent;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// Guarda em memória as decisões de acesso que o ponto de decisão registra, para o teste conferir o que a trilha recebeu:
/// quantas decisões, de qual permissão, com qual resultado e qual sensibilidade.
/// </summary>
public sealed class RegistroDeDecisoesDeTeste : IRegistroOperacionalRestrito
{
    private readonly ConcurrentQueue<RegistroDecisaoAcesso> _registrados = new();

    public IReadOnlyList<RegistroDecisaoAcesso> Registrados => [.. _registrados];

    public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registros);

        foreach (RegistroDecisaoAcesso registro in registros)
        {
            _registrados.Enqueue(registro);
        }

        return Task.CompletedTask;
    }
}

/// <summary>Registro em memória das decisões de acesso nos hosts de teste.</summary>
public static class RegistroDeDecisoesDeTesteExtensions
{
    public static IServiceCollection AdicionarRegistroDeDecisoesDeTeste(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (!services.Any(d => d.ServiceType == typeof(RegistroDeDecisoesDeTeste)))
        {
            services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<RegistroDeDecisoesDeTeste, RegistroDeDecisoesDeTeste>());
        }

        services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(sp => sp.GetRequiredService<RegistroDeDecisoesDeTeste>()));
        return services;
    }
}
