namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Campi;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Duas gravações simultâneas da mesma sigla: uma vence e a outra recebe a recusa de sigla já
/// existente (409, campo <c>sigla</c>), nunca erro interno. Uma barreira na consulta prévia de sigla
/// faz as duas conferirem antes de qualquer uma gravar, de modo que só o índice único do banco
/// decide a corrida. A barreira existe apenas no servidor de teste criado por cada teste deste arquivo.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class SiglaSimultaneaDoCampusTests
{
    private const string CaminhoDosCampi = "/api/configuracao/admin/campi";
    private const string CodigoDaSiglaJaExistente = "uniplus.configuracao.campus.sigla_ja_existe";

    private readonly ConfiguracaoEndpointFixture _fixture;

    public SiglaSimultaneaDoCampusTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    private static string SiglaUnica(string prefixo) => $"{prefixo}{Guid.NewGuid().ToString("N")[..6]}";

    private static HttpRequestMessage Requisicao(HttpMethod metodo, string caminho, object corpo)
    {
        HttpRequestMessage request = new(metodo, new Uri(caminho, UriKind.Relative))
        {
            Content = JsonContent.Create(corpo),
        };
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return request;
    }

    private static async Task<HttpResponseMessage> Enviar(WebApplicationFactory<HostAssemblyMarker> servidor, HttpMethod metodo, string caminho, object corpo)
    {
        using HttpClient client = servidor.CreateClient();
        using HttpRequestMessage request = Requisicao(metodo, caminho, corpo);
        return await client.SendAsync(request);
    }

    private async Task<Guid> CriarCampus(string sigla)
    {
        HttpResponseMessage resposta = await Enviar(_fixture.Factory, HttpMethod.Post, CaminhoDosCampi, DadosCampus.CampusDeTeste(sigla));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        return await resposta.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task ConferirRecusaDeSiglaJaExistenteAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be(CodigoDaSiglaJaExistente);

        JsonElement errors = doc.RootElement.GetProperty("errors");
        errors.GetArrayLength().Should().Be(1);
        errors[0].GetProperty("field").GetString().Should().Be("sigla");
        errors[0].GetProperty("code").GetString().Should().Be(CodigoDaSiglaJaExistente);
    }

    private static WebApplicationFactory<HostAssemblyMarker> ServidorComBarreira(
        WebApplicationFactory<HostAssemblyMarker> baseDoTeste, BarreiraDaConsultaDeSigla barreira) =>
        baseDoTeste.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(barreira))));

    private async Task<int> ContarCampiComSiglaAsync(string sigla)
    {
        using IServiceScope escopo = _fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        string normalizada = sigla.ToUpperInvariant();

        return await db.Campi.AsNoTracking().CountAsync(c => c.Sigla == normalizada);
    }

    private async Task<HttpResponseMessage[]> EnviarJuntasComBarreiraAsync(
        BarreiraDaConsultaDeSigla barreira, params (HttpMethod Metodo, string Caminho, object Corpo)[] pedidos)
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = ServidorComBarreira(_fixture.Factory, barreira);

        // Sobe o servidor antes de armar a barreira, para que a subida não dispute com as requisições.
        using HttpClient subida = servidor.CreateClient();
        barreira.Armar();
        try
        {
            return await Task.WhenAll(pedidos.Select(p => Enviar(servidor, p.Metodo, p.Caminho, p.Corpo)));
        }
        finally
        {
            barreira.Desarmar();
        }
    }

    [Fact(DisplayName = "Dois POST com a mesma sigla, ambos já conferidos antes de gravar: um 201, um 409 no campo sigla e uma só linha")]
    public async Task Criar_MesmaSiglaSimultanea_UmCriadoEOutroRecusadoNoCampoSigla()
    {
        string sigla = SiglaUnica("C");
        object segundo = new { sigla, nome = "Campus Outro Nome", cidadeCodigoIbge = "1501402", cidadeNome = "Belém", cidadeUf = "PA" };
        BarreiraDaConsultaDeSigla barreira = new(participantes: 2);

        HttpResponseMessage[] respostas = await EnviarJuntasComBarreiraAsync(
            barreira,
            (HttpMethod.Post, CaminhoDosCampi, DadosCampus.CampusDeTeste(sigla)),
            (HttpMethod.Post, CaminhoDosCampi, segundo));

        barreira.Chegadas.Should().Be(2);
        respostas.Select(r => (int)r.StatusCode).Order().Should().Equal(201, 409);
        await ConferirRecusaDeSiglaJaExistenteAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict));
        (await ContarCampiComSiglaAsync(sigla)).Should().Be(1);
    }

    [Fact(DisplayName = "Dois PUT de campi diferentes para a mesma sigla nova, ambos já conferidos antes de gravar: um 204, um 409 no campo sigla e um só campus com ela")]
    public async Task Atualizar_MesmaSiglaNovaSimultanea_UmAtualizadoEOutroRecusadoNoCampoSigla()
    {
        Guid idA = await CriarCampus(SiglaUnica("A"));
        Guid idB = await CriarCampus(SiglaUnica("B"));
        string siglaNova = SiglaUnica("N");
        BarreiraDaConsultaDeSigla barreira = new(participantes: 2);

        HttpResponseMessage[] respostas = await EnviarJuntasComBarreiraAsync(
            barreira,
            (HttpMethod.Put, $"{CaminhoDosCampi}/{idA}", AtualizacaoPara(idA, siglaNova)),
            (HttpMethod.Put, $"{CaminhoDosCampi}/{idB}", AtualizacaoPara(idB, siglaNova)));

        barreira.Chegadas.Should().Be(2);
        respostas.Select(r => (int)r.StatusCode).Order().Should().Equal(204, 409);
        await ConferirRecusaDeSiglaJaExistenteAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict));
        (await ContarCampiComSiglaAsync(siglaNova)).Should().Be(1);
    }

    private static object AtualizacaoPara(Guid id, string sigla) => new
    {
        id,
        sigla,
        nome = "Campus Atualizado",
        cidadeCodigoIbge = "1504208",
        cidadeNome = "Marabá",
        cidadeUf = "PA",
    };
}
