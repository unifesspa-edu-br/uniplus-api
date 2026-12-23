namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Hosting;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine.Runtime;

[Collection(CascadingCollection.Name)]
public sealed class RegistroDoEncerramentoDasFilasTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Toda fila que a API de teste escuta aparece como encerrada quando a API termina")]
    public async Task Encerrar_ApiDeTeste_RegistraOFimDeCadaFila()
    {
        string api;
        string[] filas;
        await using (WebApplicationFactory<HostAssemblyMarker> fabrica = fixture.Factory.WithWebHostBuilder(static _ => { }))
        {
            IWolverineRuntime wolverine = fabrica.Services.GetRequiredService<IWolverineRuntime>();
            api = wolverine.Options.UniqueNodeId.ToString();
            filas = [.. wolverine.Endpoints.ActiveListeners().Select(static f => f.Uri.ToString())];
        }

        filas.Should().Contain(static f => f.StartsWith("postgresql:", StringComparison.Ordinal))
            .And.Contain(static f => f.StartsWith("dbcontrol:", StringComparison.Ordinal));
        ConferirRegistro(api, filas);
    }

    private static void ConferirRegistro(string api, string[] filas)
    {
        Filas(api, RegistroDoEncerramentoDasFilas.Encerrando).Should().BeEquivalentTo(filas);
        Filas(api, RegistroDoEncerramentoDasFilas.Encerrada).Should().ContainSingle();

        // O Wolverine avisa o fim de cada fila em segundo plano; o último aviso pode chegar depois do fim da API.
        SpinWait.SpinUntil(() => Filas(api, RegistroDoEncerramentoDasFilas.Parou).Length >= filas.Length, TimeSpan.FromSeconds(10));
        Filas(api, RegistroDoEncerramentoDasFilas.Parou).Should().BeEquivalentTo(filas);
    }

    private static string[] Filas(string api, string evento) =>
        [.. RegistroDoEncerramentoDasFilas.Ler()
            .Select(static linha => linha.Split('\t'))
            .Where(colunas => colunas[1] == api && colunas[2] == evento)
            .Select(static colunas => colunas[3])];
}
