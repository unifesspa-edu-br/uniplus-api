namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cors;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

/// <summary>
/// Os dois lados da promessa de header de uma aplicação composta: o que os endpoints declaram no
/// contrato e o que a política CORS deixa o navegador entregar ao JavaScript.
/// </summary>
public static class HeadersDoContrato
{
    /// <summary>
    /// Nomes que os endpoints da aplicação prometem no contrato: os headers próprios de cada rota
    /// e o selo de entidade, declarado pelo seu próprio atributo.
    /// </summary>
    public static HashSet<string> Declarados(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(static endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .SelectMany(NomesDeclarados)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Nomes que a política padrão da aplicação autoriza o JavaScript de outra origem a ler.
    /// </summary>
    public static IReadOnlyCollection<string> ExpostosPelaPoliticaPadrao(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions opcoes =
            services.GetRequiredService<IOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>>().Value;
        CorsPolicy politica = opcoes.GetPolicy(CorsConfiguration.DefaultPolicyName)
            ?? throw new InvalidOperationException("A política CORS padrão não está registrada.");

        return [.. politica.ExposedHeaders];
    }

    // Os atributos da ação e do controlador chegam ao endpoint como metadados: é a composição que o roteamento serve.
    private static IEnumerable<string> NomesDeclarados(Endpoint endpoint)
    {
        foreach (EmiteHeaderAttribute header in endpoint.Metadata.GetOrderedMetadata<EmiteHeaderAttribute>())
        {
            yield return header.Nome;
        }

        if (endpoint.Metadata.GetMetadata<EmiteETagAttribute>() is not null)
        {
            yield return "ETag";
        }
    }
}
