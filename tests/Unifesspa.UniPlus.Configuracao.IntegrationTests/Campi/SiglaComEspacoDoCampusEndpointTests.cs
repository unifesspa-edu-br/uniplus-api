namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Campi;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class SiglaComEspacoDoCampusEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Mensagem =
        "A sigla do campus não pode conter espaços internos. Remova os espaços entre os caracteres e envie de novo.";

    [Fact]
    public async Task Criar_SiglaComEspacoInterno_RetornaRecusaNoCampoSigla()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await CampusHttpDeTeste.CriarAsync(cliente, "MAR ABA", Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await ConferirRecusaNoCampoSiglaAsync(resposta);
    }

    [Fact]
    public async Task Criar_EspacosNasPontas_RetornaCriado()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        string sigla = CampusHttpDeTeste.NovaSigla();
        using HttpResponseMessage resposta = await CampusHttpDeTeste.CriarAsync(cliente, $" {sigla} ", Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Atualizar_SiglaComEspacoInterno_RecusaEPreservaSigla()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        string sigla = CampusHttpDeTeste.NovaSigla().ToUpperInvariant();
        using HttpResponseMessage criacao = await CampusHttpDeTeste.CriarAsync(cliente, sigla, Guid.NewGuid().ToString());
        criacao.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criacao.Content.ReadFromJsonAsync<Guid>();
        using HttpRequestMessage pedido = CriarAtualizacao(id);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await ConferirRecusaNoCampoSiglaAsync(resposta);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/campi/{id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument documento = JsonDocument.Parse(await consulta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("sigla").GetString().Should().Be(sigla);
    }

    private static async Task ConferirRecusaNoCampoSiglaAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement erros = documento.RootElement.GetProperty("errors");
        erros.GetArrayLength().Should().Be(1);
        JsonElement erro = erros[0];
        erro.GetProperty("code").GetString().Should().Be("uniplus.configuracao.campus.sigla_espaco_interno_invalido");
        erro.GetProperty("field").GetString().Should().Be("sigla");
        erro.GetProperty("message").GetString().Should().Be(Mensagem);
    }

    private static HttpRequestMessage CriarAtualizacao(Guid id)
    {
        HttpRequestMessage pedido = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/campi/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { id, sigla = "MAR ABA", nome = "Campus de Teste", cidadeCodigoIbge = "1504208", cidadeNome = "Marabá", cidadeUf = "PA" });
        return pedido;
    }
}
