namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class InicioSemVersaoDoTermoNaoDeixaPendenciaNoHostTests : IAsyncLifetime, IAsyncDisposable
{
    private static readonly PedidosDeConcessaoTestBase.Persona PessoaComAcesso = new("pessoa.inicio", "Pessoa Inicio", "pessoa.inicio@uniplus-test.local");
    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("uniplus").WithUsername("uniplus_test").WithPassword("uniplus_test").Build();
    private readonly AmbienteDoHostDoMonolito _ambiente = new();
    private MonolitoApiFactory _factory = null!;
    private WebApplicationFactory<HostAssemblyMarker> _host = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_banco.StartAsync(), _ambiente.IniciarAsync());
        _ambiente.Configurar(_banco.GetConnectionString());
        _factory = new MonolitoApiFactory(_banco.GetConnectionString(), wolverineEnabled: true);
        _host = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(CenarioDaRecusaAntesDaLeitura.Relogio))));
        _ = _host.Services;
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await _factory.DisposeAsync();
        await _ambiente.DisposeAsync();
        await _banco.DisposeAsync();
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());

    [Fact(DisplayName = "O início de um banco novo não publica versão nem exige aceite")]
    public async Task Iniciar_BancoNovo_NaoPublicaVersaoNemExigeAceite()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.VersoesDoTermo.AsNoTracking().ToListAsync()).Should().BeEmpty();
        using HttpClient pessoa = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), PessoaComAcesso);
        await ConferirAusenciaDePendenciaAsync(pessoa);
        await CenarioDaRecusaAntesDaLeitura.ConcederAsync(_host.Services, PessoaComAcesso);
        await ConferirAusenciaDePendenciaAsync(pessoa);
    }

    private static async Task ConferirAusenciaDePendenciaAsync(HttpClient pessoa)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, "/api/autorizacao/aceites-pendentes");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.aceite-pendente.v1+json"));
        using HttpResponseMessage resposta = await pessoa.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetArrayLength().Should().Be(0);
    }
}
