namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.PrecedenciasFase;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// Smoke + caminho de escrita dos endpoints de <c>PrecedenciaFase</c>
/// (UNI-REQ-0064, story #851): routing, vendor media type, HATEOAS,
/// autenticação/autorização, idempotência e guardas de domínio (422) — com
/// Wolverine contra Postgres efêmero. Espelha <c>TipoFaseEndpointTests</c>.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class PrecedenciaFaseEndpointTests
{
    private readonly ConfiguracaoEndpointFixture _fixture;

    public PrecedenciaFaseEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "GET /api/configuracao/precedencias-fase retorna 200 com Content-Type vendor MIME")]
    public async Task Listar_Retorna200ComVendorMime()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/configuracao/precedencias-fase", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType
            .Should().Be("application/vnd.uniplus.precedencia-fase.v1+json");
    }

    [Fact(DisplayName = "GET /api/configuracao/precedencias-fase/{id} retorna 404 quando inexistente")]
    public async Task ObterPorId_NaoExiste_Retorna404()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/configuracao/precedencias-fase/{Guid.NewGuid()}", UriKind.Relative));

        await RespostaDeNaoEncontrado.ConferirAsync(response, "uniplus.configuracao.precedencia_fase.nao_encontrada");
    }

    [Fact(DisplayName = "POST /api/configuracao/admin/precedencias-fase sem autenticação retorna 401")]
    public async Task Criar_SemAuth_Retorna401()
    {
        using HttpClient client = _fixture.Factory.CreateDefaultClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/configuracao/admin/precedencias-fase", UriKind.Relative));
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "POST sem Idempotency-Key retorna 400")]
    public async Task Criar_SemIdempotencyKey_Retorna400()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/configuracao/admin/precedencias-fase", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "POST cria (201) e o GET subsequente retorna os campos + HATEOAS")]
    public async Task Criar_ComAuthEIdempotency_Retorna201EPersiste()
    {
        var body = new { antecessoraCodigo = "CLASSIFICACAO", sucessoraCodigo = "MATRICULA", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage criar = await EnviarPostAdmin(client, body);

        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criar.Content.ReadFromJsonAsync<Guid>();
        id.Should().NotBe(Guid.Empty);

        HttpResponseMessage obter = await client.GetAsync(
            new Uri($"/api/configuracao/precedencias-fase/{id}", UriKind.Relative));
        obter.StatusCode.Should().Be(HttpStatusCode.OK);

        await VerificarPrecedenciaCriadaAsync(obter);
    }

    private static async Task VerificarPrecedenciaCriadaAsync(HttpResponseMessage obter)
    {
        using JsonDocument doc = JsonDocument.Parse(await obter.Content.ReadAsStringAsync());
        JsonElement root = doc.RootElement;
        root.GetProperty("antecessoraCodigo").GetString().Should().Be("CLASSIFICACAO");
        root.GetProperty("sucessoraCodigo").GetString().Should().Be("MATRICULA");
        root.GetProperty("permiteSobreposicao").GetBoolean().Should().BeFalse();
        root.TryGetProperty("_links", out _).Should().BeTrue("HATEOAS Level 1 expõe _links.self (ADR-0029)");
    }

    [Fact(DisplayName = "POST com self-loop retorna 422")]
    public async Task Criar_SelfLoop_Retorna422()
    {
        var body = new { antecessoraCodigo = "CHAMADA", sucessoraCodigo = "CHAMADA", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdmin(client, body);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "POST com código fora do conjunto canônico retorna 422")]
    public async Task Criar_ForaDoCanonico_Retorna422()
    {
        var body = new { antecessoraCodigo = "ENTREVISTA_FINAL", sucessoraCodigo = "MATRICULA", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdmin(client, body);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "POST com aresta já existente entre vivas retorna 422 (ArestaDuplicada)")]
    public async Task Criar_ArestaDuplicada_Retorna422()
    {
        var body = new { antecessoraCodigo = "ENSALAMENTO", sucessoraCodigo = "CHAMADA", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage primeiro = await EnviarPostAdmin(client, body);
        primeiro.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage segundo = await EnviarPostAdmin(client, body);
        segundo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "ADR-0125: POST com antecessora e sucessora vazias ao mesmo tempo devolve as duas violações em errors[], campo em camelCase")]
    public async Task Criar_AmbosOsCodigosVazios_DevolveAsDuasViolacoesEmErrors()
    {
        var body = new { antecessoraCodigo = "", sucessoraCodigo = "", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdmin(client, body);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.precedencia_fase.antecessora_codigo_obrigatorio");

        JsonElement errors = doc.RootElement.GetProperty("errors");
        errors.GetArrayLength().Should().Be(2);
        errors[0].GetProperty("field").GetString().Should().Be("antecessoraCodigo");
        errors[1].GetProperty("field").GetString().Should().Be("sucessoraCodigo");
    }

    /// <summary>
    /// ADR-0125: prova que "antecessoraCodigo" genuinamente ausente do JSON (não
    /// string vazia) chega ao domínio como 422 específico, em vez de ser
    /// interceptado pelo model binding automático do <c>[ApiController]</c> — só
    /// possível porque <see cref="Application.Commands.PrecedenciasFase.CriarPrecedenciaFaseCommand.AntecessoraCodigo"/>
    /// é <c>string?</c>, não <c>string</c>.
    /// </summary>
    [Fact(DisplayName = "ADR-0125: POST com antecessoraCodigo genuinamente ausente do JSON chega ao domínio como 422 específico")]
    public async Task Criar_AntecessoraAusenteDoJson_ChegaAoDominioComoViolacaoEspecifica()
    {
        const string json = """{"sucessoraCodigo":"MATRICULA"}""";

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdminComJsonAsync(client, json);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.precedencia_fase.antecessora_codigo_obrigatorio");
    }

    [Fact(DisplayName = "POST sem antecessora e sem permiteSobreposicao devolve 422 com as duas recusas juntas, na ordem dos campos")]
    public async Task Criar_AntecessoraESobreposicaoAusentes_AcumulaAsRecusas()
    {
        const string json = """{"sucessoraCodigo":"MATRICULA"}""";

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdminComJsonAsync(client, json);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))
            .Should().Equal(
                ("antecessoraCodigo", "uniplus.configuracao.precedencia_fase.antecessora_codigo_obrigatorio"),
                ("permiteSobreposicao", "uniplus.validacao.obrigatorio"));
    }

    [Fact(DisplayName = "PUT com Id vazio (Guid.Empty) devolve 404, não mais 422 do validator removido")]
    public async Task Atualizar_IdVazio_Retorna404()
    {
        var body = new { id = Guid.Empty, permiteSobreposicao = true };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPutAdmin(client, Guid.Empty, body);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "PUT sem o campo em aresta inexistente soma a recusa e o aviso")]
    public async Task Atualizar_CampoAusenteEInexistente_Retorna422()
    {
        Guid id = Guid.CreateVersion7();

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarPutAdmin(client, id, new { id });
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.validacao.obrigatorio");
        JsonElement[] erros = doc.RootElement.GetProperty("errors").EnumerateArray().ToArray();
        ConferirRecusasDaArestaInexistente(erros);
    }

    private static void ConferirRecusasDaArestaInexistente(JsonElement[] erros)
    {
        erros.Should().HaveCount(2);
        erros[0].GetProperty("field").GetString().Should().Be("permiteSobreposicao");
        erros[0].GetProperty("code").GetString().Should().Be(RecusaDeCampoObrigatorioNoDominio.Code);
        erros[1].TryGetProperty("field", out _).Should().BeFalse();
        erros[1].GetProperty("code").GetString().Should().Be("uniplus.configuracao.precedencia_fase.nao_encontrada");
    }

    [Fact(DisplayName = "PUT altera PermiteSobreposicao mantendo o par imutável; sem o campo ou com ele nulo, retorna 422 e não apaga o valor")]
    public async Task Atualizar_TrocaSobreposicaoEReplayIdempotente()
    {
        var criarBody = new { antecessoraCodigo = "AVALIACAO", sucessoraCodigo = "CLASSIFICACAO", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage criar = await EnviarPostAdmin(client, criarBody);
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criar.Content.ReadFromJsonAsync<Guid>();

        var atualizarBody = new { id, permiteSobreposicao = true };
        HttpResponseMessage atualizar = await EnviarPutAdmin(client, id, atualizarBody);
        atualizar.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await ConferirRecusaDaSobreposicaoAusenteAsync(client, id);
        await VerificarSobreposicaoAtualizadaAsync(client, id);
    }

    private static async Task ConferirRecusaDaSobreposicaoAusenteAsync(HttpClient client, Guid id)
    {
        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(await EnviarPutAdmin(client, id, new { id }), "permiteSobreposicao");
        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(
            await EnviarPutAdmin(client, id, new { id, permiteSobreposicao = (bool?)null }), "permiteSobreposicao");
    }

    private static async Task VerificarSobreposicaoAtualizadaAsync(HttpClient client, Guid id)
    {
        HttpResponseMessage obter = await client.GetAsync(
            new Uri($"/api/configuracao/precedencias-fase/{id}", UriKind.Relative));
        using JsonDocument doc = JsonDocument.Parse(await obter.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("permiteSobreposicao").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("antecessoraCodigo").GetString().Should().Be("AVALIACAO", "o par é imutável");
    }

    [Fact(DisplayName = "DELETE remove (soft-delete) e o GET subsequente retorna 404")]
    public async Task Remover_SoftDeleteEGetSubsequenteRetorna404()
    {
        var criarBody = new { antecessoraCodigo = "HABILITACAO", sucessoraCodigo = "CHAMADA", permiteSobreposicao = false };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage criar = await EnviarPostAdmin(client, criarBody);
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criar.Content.ReadFromJsonAsync<Guid>();

        await RemoverPrecedenciaAsync(client, id);

        HttpResponseMessage obter = await client.GetAsync(
            new Uri($"/api/configuracao/precedencias-fase/{id}", UriKind.Relative));
        obter.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task RemoverPrecedenciaAsync(HttpClient client, Guid id)
    {
        using HttpRequestMessage removerRequest = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/precedencias-fase/{id}", UriKind.Relative));
        removerRequest.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        removerRequest.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        HttpResponseMessage remover = await client.SendAsync(removerRequest);
        remover.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static Task<HttpResponseMessage> EnviarPostAdminComJsonAsync(HttpClient client, string json) =>
        EnviarAdminAsync(client, HttpMethod.Post, new Uri("/api/configuracao/admin/precedencias-fase", UriKind.Relative),
            new StringContent(json, Encoding.UTF8, "application/json"));

    private static Task<HttpResponseMessage> EnviarPostAdmin(HttpClient client, object body) =>
        EnviarAdminAsync(client, HttpMethod.Post, new Uri("/api/configuracao/admin/precedencias-fase", UriKind.Relative),
            JsonContent.Create(body));

    private static Task<HttpResponseMessage> EnviarPutAdmin(HttpClient client, Guid id, object body) =>
        EnviarAdminAsync(client, HttpMethod.Put, new Uri($"/api/configuracao/admin/precedencias-fase/{id}", UriKind.Relative),
            JsonContent.Create(body));

    private static async Task<HttpResponseMessage> EnviarAdminAsync(
        HttpClient client, HttpMethod method, Uri uri, HttpContent content)
    {
        using HttpRequestMessage request = new(method, uri);
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = content;
        return await client.SendAsync(request);
    }
}
