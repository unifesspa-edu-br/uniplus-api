namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Xunit.Abstractions;

[Collection(CascadingCollection.Name)]
[Trait("Categoria", "Medicao")]
public sealed class VolumeDoParecerEndpointTests(CascadingFixture fixture, ITestOutputHelper saida)
{
    [Theory]
    [InlineData(1000)]
    [InlineData(500)]
    public async Task Decidir_MuitasInscricoesFavoraveis_GravaTodosOsDeferimentos(int quantidade)
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        ContadorDeComandosDoParecer contador = new();
        await using WebApplicationFactory<Unifesspa.UniPlus.Host.HostAssemblyMarker> host = CriarHost(contador);
        await AquecerAsync(c, host);
        contador.Reiniciar();
        IReadOnlyList<Guid> ids = await c.CriarInscricoesEmLoteAsync(quantidade);
        await MedirEConferirAsync(c, ids, quantidade, host, contador);
    }

    private static async Task AquecerAsync(CenarioDoParecerDaBanca c,
        WebApplicationFactory<Unifesspa.UniPlus.Host.HostAssemblyMarker> host)
    {
        IReadOnlyList<Guid> ids = await c.CriarInscricoesEmLoteAsync(20);
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = CriarPedido(c, ids);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
    }

    private async Task MedirEConferirAsync(CenarioDoParecerDaBanca c, IReadOnlyList<Guid> ids, int quantidade,
        WebApplicationFactory<Unifesspa.UniPlus.Host.HostAssemblyMarker> host, ContadorDeComandosDoParecer contador)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = CriarPedido(c, ids);
        Stopwatch relogio = Stopwatch.StartNew();
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        relogio.Stop();
        Imprimir(quantidade, relogio, contador);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        (await c.LerDecisoesAsync()).Should().HaveCount(quantidade + 20);
    }

    private void Imprimir(int quantidade, Stopwatch relogio, ContadorDeComandosDoParecer contador)
    {
        (int comandos, double tempo) = contador.Ler();
        string linha = FormattableString.Invariant($"MEDICAO parecer inscricoes={quantidade} tempoTotalMs={relogio.Elapsed.TotalMilliseconds:F2} tempoComATravaPresaMs={tempo:F2} comandosSql={comandos}");
        saida.WriteLine(linha);
        Console.WriteLine(linha);
    }

    private WebApplicationFactory<Unifesspa.UniPlus.Host.HostAssemblyMarker> CriarHost(ContadorDeComandosDoParecer contador) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(contador, new ObservadorDoCommitDoParecer(contador)))));

    private static HttpRequestMessage CriarPedido(CenarioDoParecerDaBanca c, IReadOnlyList<Guid> ids)
    {
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{c.ProcessoId}/fases/{c.FaseId}/bancas/{c.BancaId}/decisoes-da-homologacao", UriKind.Relative));
        string corpo = JsonSerializer.Serialize(new { resultado = "DEFERIDA", motivoId = c.MotivoFavoravelId, inscricaoIds = ids });
        pedido.Content = new StringContent(corpo, Encoding.UTF8, "application/json");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, c.Conta);
        return pedido;
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
