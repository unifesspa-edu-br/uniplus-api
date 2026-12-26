namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A API num relógio logo depois do fim do envio: uma para a classe de teste inteira, descartada no fim dela.</summary>
public sealed class ApiNoInstanteDaPublicacao : IDisposable
{
    private WebApplicationFactory<HostAssemblyMarker>? _api;

    internal WebApplicationFactory<HostAssemblyMarker> Sobre(CascadingFixture fixture) =>
        _api ??= fixture.Factory.WithWebHostBuilder(static construtor => construtor.ConfigureServices(static servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new RelogioFixo(PublicacaoDoResultadoNoHostDeTeste.Agora)));
            servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<IOptions<TravaDoProcessoOptions>>(
                Options.Create(new TravaDoProcessoOptions { EsperaMaxima = TimeSpan.FromSeconds(30) })));
        }));

    public void Dispose() => _api?.Dispose();
}
