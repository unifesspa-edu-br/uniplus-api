namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using System.Globalization;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using Unifesspa.UniPlus.Host;

internal static class EsperaPelaTravaNoHost
{
    internal static readonly TimeSpan EsperaLonga = TimeSpan.FromSeconds(30);

    internal static void DefinirAEspera(IWebHostBuilder construtor, TimeSpan espera) =>
        construtor.ConfigureAppConfiguration((_, configuracao) => configuracao.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TravaDoProcesso:EsperaMaxima"] = espera.ToString("c", CultureInfo.InvariantCulture),
        }));

    internal static WebApplicationFactory<HostAssemblyMarker> Derivar(WebApplicationFactory<HostAssemblyMarker> host) =>
        host.WithWebHostBuilder(construtor => DefinirAEspera(construtor, EsperaLonga));
}
