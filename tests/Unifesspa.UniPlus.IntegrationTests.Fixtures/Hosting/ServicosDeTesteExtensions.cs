namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

/// <summary>Centraliza alterações de registros de serviços nos testes.</summary>
public static class ServicosDeTesteExtensions
{
    /// <summary>Substitui os registros existentes e guarda seus tempos de vida para conferência.</summary>
    public static IServiceCollection TrocarServicoDeTeste(this IServiceCollection services, ServiceDescriptor substituto)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(substituto);
        Substituir(services, substituto);
        return services;
    }

    /// <summary>Remove um registro específico de serviço hospedado, preservando os demais.</summary>
    public static IServiceCollection RemoverServicoHospedadoDeTeste(this IServiceCollection services, ServiceDescriptor descritor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(descritor);
        if (descritor.ServiceType != typeof(IHostedService))
        {
            throw new InvalidOperationException("Somente registros de IHostedService podem ser removidos seletivamente.");
        }

        RemoverUm(services, descritor);
        return services;
    }

    private static void Substituir(IServiceCollection services, ServiceDescriptor substituto)
    {
        ServiceDescriptor[] originais = [.. services.Where(d => d.ServiceType == substituto.ServiceType)];
        if (originais.Length == 0)
        {
            throw new InvalidOperationException($"O serviço {substituto.ServiceType} não está registrado; use AdicionarServicoDeTeste.");
        }

        Remover(services, originais);
        services.Add(substituto);
        services.AddSingleton(new TrocaDeServico(substituto.ServiceType, originais.Select(d => d.Lifetime).ToArray(), substituto.Lifetime));
    }

    /// <summary>Acrescenta um tipo ainda não registrado.</summary>
    public static IServiceCollection AdicionarServicoDeTeste(this IServiceCollection services, ServiceDescriptor servico)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(servico);
        if (services.Any(d => d.ServiceType == servico.ServiceType
            || d.ImplementationInstance is RemocaoDeServico remocao && remocao.Tipo == servico.ServiceType))
        {
            throw new InvalidOperationException($"O serviço {servico.ServiceType} já está registrado; use TrocarServicoDeTeste.");
        }

        services.Add(servico);
        return services;
    }

    /// <summary>Acrescenta uma implementação a um serviço consumido como coleção (<see cref="IEnumerable{T}"/>).</summary>
    public static IServiceCollection AcrescentarAoConjuntoDeRegistros(this IServiceCollection services, ServiceDescriptor servico)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(servico);
        services.TryAddEnumerable(servico);
        return services;
    }

    private static void RemoverUm(IServiceCollection services, ServiceDescriptor descritor)
    {
        if (!services.Remove(descritor))
        {
            throw new InvalidOperationException($"O registro de {descritor.ServiceType} não foi encontrado.");
        }

        services.AddSingleton(new RemocaoDeServico(descritor.ServiceType));
    }

    private static void Remover(IServiceCollection services, IEnumerable<ServiceDescriptor> descritores)
    {
        foreach (ServiceDescriptor descritor in descritores)
        {
            services.Remove(descritor);
        }
    }

    private sealed record RemocaoDeServico(Type Tipo);

    internal sealed record TrocaDeServico(Type Tipo, ServiceLifetime[] TemposOriginais, ServiceLifetime TempoSubstituto);
}
