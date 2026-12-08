namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposBanca;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// Smoke + caminho de escrita dos endpoints de <c>TipoBanca</c> (UNI-REQ-0139):
/// routing, vendor media type, HATEOAS, autenticação/autorização, idempotência,
/// vocabulário fechado (422) e unicidade do código (409) — com Wolverine contra
/// Postgres efêmero. Cada teste que persiste usa um tipo distinto.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class TipoBancaEndpointTests
{
    private readonly ConfiguracaoEndpointFixture _fixture;

    public TipoBancaEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "GET /api/configuracao/tipos-banca retorna 200 com Content-Type vendor MIME")]
    public async Task Listar_Retorna200ComVendorMime()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/configuracao/tipos-banca", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType
            .Should().Be("application/vnd.uniplus.tipo-banca.v1+json");
    }

    [Fact(DisplayName = "GET /api/configuracao/tipos-banca/{id} retorna 404 quando inexistente")]
    public async Task ObterPorId_NaoExiste_Retorna404()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/configuracao/tipos-banca/{Guid.NewGuid()}", UriKind.Relative));

        await RespostaDeNaoEncontrado.ConferirAsync(response, "uniplus.configuracao.tipo_banca.nao_encontrado");
    }

    [Fact(DisplayName = "POST /api/configuracao/admin/tipos-banca sem autenticação retorna 401")]
    public async Task Criar_SemAuth_Retorna401()
    {
        using HttpClient client = _fixture.Factory.CreateDefaultClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/configuracao/admin/tipos-banca", UriKind.Relative));
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "POST sem Idempotency-Key retorna 400")]
    public async Task Criar_SemIdempotencyKey_Retorna400()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/configuracao/admin/tipos-banca", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "POST cria (201) e o GET subsequente retorna os campos + HATEOAS")]
    public async Task Criar_ComAuthEIdempotency_Retorna201EPersiste()
    {
        var body = new { codigo = "BANCA_CORRECAO_REDACOES", nome = "Banca de correção de redações", faseTipica = "Avaliação", papel = "IMPORTA_CANDIDATOS", exigeDuasOuMaisBancas = false, encerraRecursoNaPrimeiraInstancia = false, tiposDeDecisaoJulgados = Array.Empty<string>() };
        await LiberarCodigosAsync(body.codigo);

        using HttpClient client = _fixture.Factory.CreateClient();
        using JsonDocument doc = await CriarEObterAsync(client, body);

        JsonElement root = doc.RootElement;
        root.GetProperty("codigo").GetProperty("codigo").GetString().Should().Be("BANCA_CORRECAO_REDACOES");
        root.GetProperty("codigo").GetProperty("rotulo").GetString().Should().Be("Banca de correção de redações");
        root.GetProperty("nome").GetString().Should().Be("Banca de correção de redações");
        root.GetProperty("faseTipica").GetString().Should().Be("Avaliação");
        root.TryGetProperty("_links", out _).Should().BeTrue("HATEOAS Level 1 expõe _links.self (ADR-0029)");
    }

    [Theory(DisplayName = "POST com os códigos acrescentados ao vocabulário de tipos de banca cria (201)")]
    [InlineData(
        "BANCA_HETEROIDENTIFICACAO", "Banca de heteroidentificação", "Heteroidentificação",
        "Procedimento complementar à autodeclaração em que a comissão avalia os traços físicos da pessoa candidata para validar seu direito a vagas reservadas para pessoas negras (pretas e pardas) em concursos públicos ou vestibulares.")]
    [InlineData(
        "BANCA_BIOPSICOSSOCIAL", "Banca de avaliação biopsicossocial", "Avaliação biopsicossocial",
        "Comissão multiprofissional responsável por realizar a avaliação que define se a pessoa candidata com deficiência cumpre os requisitos legais para concorrer às vagas reservadas em concursos públicos ou vestibulares.")]
    [InlineData(
        "BANCA_HOMOLOGACAO_INSCRICOES", "Banca de homologação das inscrições", "Homologação das inscrições",
        "Banca que analisa e homologa as inscrições dos candidatos.")]
    [InlineData(
        "BANCA_IMPORTACAO_NOTAS_INEP", "Banca de importação das notas do INEP", "Avaliação",
        "Banca que importa as notas do INEP quando o processo usa a nota do ENEM com inscrição própria.")]
    [InlineData(
        "BANCA_IMPORTACAO_CANDIDATOS", "Banca de importação de candidatos", "Inscrição",
        "Banca que importa candidatos de fora quando o processo não tem inscrição própria.")]
    public async Task Criar_ComCodigoAcrescentadoAoVocabulario_Retorna201(
        string codigo, string nome, string faseTipica, string descricao)
    {
        var body = new { codigo, nome, faseTipica, descricao, papel = "IMPORTA_CANDIDATOS", exigeDuasOuMaisBancas = false, encerraRecursoNaPrimeiraInstancia = false, tiposDeDecisaoJulgados = Array.Empty<string>() };
        await LiberarCodigosAsync(codigo);

        using HttpClient client = _fixture.Factory.CreateClient();
        using JsonDocument doc = await CriarEObterAsync(client, body);

        doc.RootElement.GetProperty("codigo").GetProperty("codigo").GetString().Should().Be(codigo);
        doc.RootElement.GetProperty("descricao").GetString().Should().Be(descricao);
    }

    [Fact(DisplayName = "POST com código fora do vocabulário de tipos de banca retorna 422")]
    public async Task Criar_ForaDoVocabulario_Retorna422()
    {
        var body = new { codigo = "BANCA_LOGISTICA", nome = "x" };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdmin(client, body);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "POST com código fora do vocabulário lista os tipos aceitos e não repete o código enviado")]
    public async Task Criar_ForaDoVocabulario_ListaOsAceitosSemRepetirOEnviado()
    {
        var body = new { codigo = "BANCA_LOGISTICA", nome = "x" };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdmin(client, body);

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("detail").GetString().Should()
            .Contain("Banca de análise documental")
            .And.Contain("Banca de importação de candidatos")
            .And.NotContain("BANCA_LOGISTICA");
    }

    [Fact(DisplayName = "POST com código já existente entre vivos retorna 409")]
    public async Task Criar_CodigoDuplicado_Retorna409()
    {
        var body = new { codigo = "BANCA_ANALISE_DOCUMENTAL", nome = "Banca de análise documental", papel = "IMPORTA_CANDIDATOS", exigeDuasOuMaisBancas = false, encerraRecursoNaPrimeiraInstancia = false, tiposDeDecisaoJulgados = Array.Empty<string>() };
        await LiberarCodigosAsync(body.codigo);

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage primeiro = await EnviarPostAdmin(client, body);
        primeiro.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage segundo = await EnviarPostAdmin(client, body);
        segundo.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact(DisplayName = "ADR-0125: POST com código fora do vocabulário e nome ausente devolve as duas violações em errors[], campo em camelCase")]
    public async Task Criar_ForaDoCanonicoENomeAusente_DevolveAsDuasViolacoesEmErrors()
    {
        var body = new { codigo = "BANCA_LOGISTICA", nome = "", papel = "IMPORTA_CANDIDATOS", exigeDuasOuMaisBancas = false, encerraRecursoNaPrimeiraInstancia = false, tiposDeDecisaoJulgados = Array.Empty<string>() };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await EnviarPostAdmin(client, body);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_banca.codigo_fora_do_conjunto_canonico");

        JsonElement errors = doc.RootElement.GetProperty("errors");
        errors.GetArrayLength().Should().Be(2);
        errors[0].GetProperty("field").GetString().Should().Be("codigo");
        errors[1].GetProperty("field").GetString().Should().Be("nome");
    }

    /// <summary>
    /// ADR-0125: prova que "codigo" genuinamente ausente do JSON (não string
    /// vazia) chega ao domínio como 422 específico, não ao 400 genérico do
    /// ASP.NET — só possível porque
    /// <see cref="Application.Commands.TiposBanca.CriarTipoBancaCommand.Codigo"/>
    /// é <c>string?</c>, não <c>string</c>.
    /// </summary>
    [Fact(DisplayName = "ADR-0125: POST com código genuinamente ausente do JSON chega ao domínio como 422 específico")]
    public async Task Criar_CodigoAusenteDoJson_ChegaAoDominioComoViolacaoEspecifica()
    {
        const string json = """{"nome":"Banca de teste"}""";

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = PostAdminComChaveDeIdempotencia();
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_banca.codigo_obrigatorio");
    }

    [Fact(DisplayName = "PUT com Id inexistente e Nome vazio devolve 422")]
    public async Task Atualizar_IdInexistenteENomeVazio_Retorna422()
    {
        var body = new { id = Guid.NewGuid(), nome = "" };

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/tipos-banca/{body.id}", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(body);

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_banca.nome_obrigatorio");
    }

    private Task LiberarCodigosAsync(params string[] codigos) =>
        TiposDeBancaDeTeste.ApagarAsync(_fixture.ConnectionString, codigos);

    private static async Task<HttpResponseMessage> EnviarPostAdmin(HttpClient client, object body)
    {
        using HttpRequestMessage request = PostAdminComChaveDeIdempotencia();
        request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage PostAdminComChaveDeIdempotencia()
    {
        HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/configuracao/admin/tipos-banca", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return request;
    }

    private static async Task<JsonDocument> CriarEObterAsync(HttpClient client, object body)
    {
        HttpResponseMessage criar = await EnviarPostAdmin(client, body);
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criar.Content.ReadFromJsonAsync<Guid>();
        id.Should().NotBe(Guid.Empty);

        HttpResponseMessage obter = await client.GetAsync(
            new Uri($"/api/configuracao/tipos-banca/{id}", UriKind.Relative));
        obter.StatusCode.Should().Be(HttpStatusCode.OK);

        return JsonDocument.Parse(await obter.Content.ReadAsStringAsync());
    }
}
