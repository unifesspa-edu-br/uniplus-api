namespace Unifesspa.UniPlus.Host.IntegrationTests.Perfis;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Tempo;

/// <summary>
/// Host com o relógio controlável, um por classe de teste: subir um por teste acumulava memória, e mantê-lo vivo depois
/// da classe faria o consumidor dele disputar com o host da fixture as mensagens das demais classes.
/// </summary>
public sealed class HostDaRevisaoDasConcessoes : IDisposable
{
    private readonly Lock _trava = new();
    private WebApplicationFactory<HostAssemblyMarker>? _host;

    internal RelogioAvancavelDeTeste Relogio { get; } = new();

    internal WebApplicationFactory<HostAssemblyMarker> Obter(MonolitoDaInstalacaoFixture fixture)
    {
        lock (_trava)
        {
            return _host ??= fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            {
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new RelogioEmMicrossegundos(Relogio)));
            }));
        }
    }

    public void Dispose()
    {
        _host?.Dispose();
    }
}
