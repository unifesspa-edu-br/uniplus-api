namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;

/// <summary>O host que atende a candidata de teste, com o relógio que o cenário move.</summary>
/// <param name="vinculo">Quem responde pelo sistema acadêmico; sem ele, a consulta desligada do host.</param>
internal sealed class HostDaCandidataDeTeste(CascadingFixture fixture, IConsultaDoVinculoAtivo? vinculo = null) : IAsyncDisposable
{
    public RelogioControlado Relogio { get; } = new();

    public WebApplicationFactory<HostAssemblyMarker> Host => field ??= Criar();

    public async ValueTask DisposeAsync() => await Host.DisposeAsync();

    private WebApplicationFactory<HostAssemblyMarker> Criar() =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(Relogio));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(GeoQueConfirma()));
            if (vinculo is not null) servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => vinculo));
        }));
}
