namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class VersaoUmDoTermoPublicadaPorPessoaNoHostTests : IAsyncLifetime, IAsyncDisposable
{
    private static readonly PedidosDeConcessaoTestBase.Persona GestorPublicador = new("gestor.publicacao", "Gestor Publicacao", "gestor.publicacao@uniplus-test.local");
    private static readonly PedidosDeConcessaoTestBase.Persona GestoraInstalada = new("gestora.publicacao", "Gestora Publicacao", "gestora.publicacao@uniplus-test.local");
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
        await CenarioDaRecusaAntesDaLeitura.InstalarGestoresAsync(_host.Services, GestorPublicador, GestoraInstalada);
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await _factory.DisposeAsync();
        await _ambiente.DisposeAsync();
        await _banco.DisposeAsync();
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());

    [Fact(DisplayName = "O gestor instalado publica a primeira versão e fica registrado como autor")]
    public async Task Publicar_PrimeiraVersaoAposInstalacao_FicaVigenteComGestorComoAutor()
    {
        using HttpClient gestor = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), GestorPublicador);
        using HttpResponseMessage resposta = await TermoNoHostTestBase.PublicarAsync(gestor, "primeira versão", null, true);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        Guid id = documento.RootElement.GetProperty("id").GetGuid();
        documento.RootElement.GetProperty("numero").GetInt32().Should().Be(1);
        documento.RootElement.GetProperty("vigente").GetBoolean().Should().BeTrue();
        await ConferirVersaoVigenteEAutorAsync(id);
    }

    private async Task ConferirVersaoVigenteEAutorAsync(Guid id)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        ITermoDeConfidencialidadeRepository termos = escopo.ServiceProvider.GetRequiredService<ITermoDeConfidencialidadeRepository>();
        VersaoDoTermoDeConfidencialidade? vigente = await termos.ObterVigenteAsync();
        vigente.Should().NotBeNull();
        vigente!.Id.Should().Be(id);
        vigente.Numero.Should().Be(1);
        vigente.AutorEmissor.Should().Be(TestAuthHandler.DefaultIssuer);
        vigente.AutorContaId.Should().Be(GestorPublicador.ContaId.ToString());
    }
}
