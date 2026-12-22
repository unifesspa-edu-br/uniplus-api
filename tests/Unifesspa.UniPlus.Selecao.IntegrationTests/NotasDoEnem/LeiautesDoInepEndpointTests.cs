namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// O catálogo de leiautes do INEP na API: restrito a quem tem a permissão de consultar, filtrável por tipo, e
/// só com os leiautes ativos.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class LeiautesDoInepEndpointTests : IAsyncLifetime
{
    private const string Leandro = "leandro.viana";

    private const string Rota = "/api/selecao/leiautes-de-arquivo-do-inep";

    private readonly CascadingFixture _fixture;

    public LeiautesDoInepEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Leandro);
        await ConcessoesDeTeste.ConcederPermissoesAsync(
            _fixture.Factory.Services, Leandro, PermissaoSelecao.LeiautesInepConsultar.Codigo);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static HttpRequestMessage Requisicao(string url, bool autenticado)
    {
        HttpRequestMessage request = new(HttpMethod.Get, new Uri(url, UriKind.Relative));
        if (autenticado)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Leandro);
        }

        return request;
    }

    [Theory(DisplayName = "o filtro por tipo devolve só os leiautes daquele tipo; sem filtro, todos os ativos")]
    [InlineData("?tipo=RETORNO", "INEP_ENEM_RETORNO", new[] { "v1:20", "v2:16" })]
    [InlineData("?tipo=ENVIO", "INEP_ENEM_ENVIO", new[] { "v1:1" })]
    public async Task Listar_FiltraPorTipo(string filtro, string codigo, string[] versoesComCampos)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(Rota + filtro, autenticado: true);

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        ConferirLeiautes(doc, codigo, versoesComCampos);

        using HttpRequestMessage todos = Requisicao(Rota, autenticado: true);
        using JsonDocument ambos = JsonDocument.Parse(await (await client.SendAsync(todos)).Content.ReadAsStringAsync());
        ambos.RootElement.GetArrayLength().Should().Be(3);
    }

    private static void ConferirLeiautes(JsonDocument doc, string codigo, string[] versoesComCampos)
    {
        JsonElement[] leiautes = [.. doc.RootElement.EnumerateArray()];
        leiautes.Select(static l => $"{l.GetProperty("versao").GetString()}:{l.GetProperty("quantidadeDeCampos").GetInt32()}")
            .Should().Equal(versoesComCampos);
        leiautes.Should().OnlyContain(l => l.GetProperty("codigo").GetString() == codigo
            && l.GetProperty("hash").GetString()!.Length == 64);
    }

    [Fact(DisplayName = "tipo desconhecido é 400")]
    public async Task Listar_TipoDesconhecido_Recusa()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(Rota + "?tipo=outro", autenticado: true);

        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.leiaute_do_inep.filtro_de_tipo_invalido");
    }
}
