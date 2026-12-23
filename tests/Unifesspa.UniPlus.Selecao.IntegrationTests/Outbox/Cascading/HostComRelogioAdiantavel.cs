namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// O host da coleção, sobre o mesmo banco, com o relógio nas mãos do teste: o resultado definitivo só sai depois do fim do
/// prazo de recurso, e o teste passa desse fim sem retirar o recurso do processo.
/// </summary>
internal sealed class HostComRelogioAdiantavel : IAsyncDisposable
{
    private readonly FakeTimeProvider _relogio = new(DateTimeOffset.UtcNow);
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;

    internal HostComRelogioAdiantavel(CascadingApiFactory api, Action<IWebHostBuilder>? configurar = null)
    {
        _host = api.WithWebHostBuilder(construtor =>
        {
            configurar?.Invoke(construtor);
            construtor.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio)));
        });
        Client = _host.CreateClient();
    }

    internal HttpClient Client { get; }

    internal Task AvancarAteOFimDosPrazosAsync(Guid processoId) =>
        PrazosDeRecursoNoBanco.AvancarAteOFimAsync(_relogio, _host.Services, processoId);

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _host.DisposeAsync();
    }
}
