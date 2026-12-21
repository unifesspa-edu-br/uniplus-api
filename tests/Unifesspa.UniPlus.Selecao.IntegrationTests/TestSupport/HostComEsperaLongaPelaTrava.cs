namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using Unifesspa.UniPlus.Host;

internal static class HostComEsperaLongaPelaTrava
{
    public static WebApplicationFactory<HostAssemblyMarker> Derivar(WebApplicationFactory<HostAssemblyMarker> host) =>
        host.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["TravaDoProcesso:EsperaMaxima"] = "00:00:30" })));
}
