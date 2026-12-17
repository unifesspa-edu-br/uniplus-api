namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cors;

using AwesomeAssertions;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cors;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Apoio;

using FrameworkCorsOptions = Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions;

/// <summary>
/// Monta a política CORS padrão como a aplicação a monta, com as ações dos controllers informados
/// no lugar das que o MVC descobriria.
/// </summary>
internal static class PoliticaCorsDeTeste
{
    internal const string OrigemPermitida = "https://selecao.standalone.portaluni.com.br";

    internal static CorsPolicy Construir(bool allowAnyHeader, params Type[] controllers)
    {
        ServiceCollection services = new();
        services.AddSingleton(NullLoggerFactory.Instance);
        using AcoesDoMvcDeTeste mvc = new(controllers);
        services.AddSingleton(mvc.Acoes);
        services.AddCorsConfiguration(Configuracao(allowAnyHeader), EmProducao());

        using ServiceProvider provider = services.BuildServiceProvider();
        FrameworkCorsOptions options = provider.GetRequiredService<IOptions<FrameworkCorsOptions>>().Value;

        CorsPolicy? policy = options.GetPolicy(CorsConfiguration.DefaultPolicyName);
        policy.Should().NotBeNull();
        return policy!;
    }

    private static IConfiguration Configuracao(bool allowAnyHeader) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = OrigemPermitida,
                ["Cors:AllowAnyHeader"] = allowAnyHeader.ToString(),
            })
            .Build();

    private static IHostEnvironment EmProducao()
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns("Production");
        return environment;
    }

}
