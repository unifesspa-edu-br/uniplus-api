namespace Unifesspa.UniPlus.Selecao.IntegrationTests.RolDeRegras;


using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using CodigoDeContratoExtensions = Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions;

/// <summary>
/// Contrato HTTP da leitura do <c>regras_do_catalogo</c>: as rotas existem, exigem autenticação,
/// filtram pelo código canônico de tipo, resolvem a identidade <c>(codigo, versao)</c> e não
/// têm par de escrita.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class RegrasCatalogoEndpointTests : IAsyncLifetime
{
    private const string Leandro = "leandro.viana";

    private const string Rota = "/api/selecao/regras-catalogo";

    private readonly CascadingFixture _fixture;

    public RegrasCatalogoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Leandro);
        await ConcessoesDeTeste.ConcederPermissoesAsync(
            _fixture.Factory.Services, Leandro, PermissaoSelecao.RegrasCatalogoConsultar.Codigo);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static HttpRequestMessage Autenticada(HttpMethod metodo, string url)
    {
        HttpRequestMessage request = new(metodo, new Uri(url, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Leandro);
        return request;
    }

    private static async Task<JsonDocument> ListarAsync(HttpClient client, string query = "")
    {
        using HttpRequestMessage request = Autenticada(HttpMethod.Get, Rota + query);
        HttpResponseMessage response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "GET /regras-catalogo: configurar o processo em alguma unidade basta para ler o catálogo")]
    public async Task Listar_ComConfigurarNumaUnidade_Passa()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Leandro);
        await ConcederNaUnidadeAsync(PermissaoSelecao.ProcessosConfigurar);
        using HttpClient client = _fixture.Factory.CreateClient();

        using HttpRequestMessage request = Autenticada(HttpMethod.Get, Rota);
        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "GET /regras-catalogo: outra permissão numa unidade continua recusada")]
    public async Task Listar_ComOutraPermissaoNumaUnidade_403()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Leandro);
        await ConcederNaUnidadeAsync(PermissaoSelecao.ProcessosAcompanhar);
        using HttpClient client = _fixture.Factory.CreateClient();

        using HttpRequestMessage request = Autenticada(HttpMethod.Get, Rota);
        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task ConcederNaUnidadeAsync(PermissaoSelecao permissao)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(_fixture.Factory.Services, permissao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(
            _fixture.Factory.Services, Leandro, perfil, EscopoDaConcessao.DaUnidade(Guid.CreateVersion7()));
    }

    [Fact(DisplayName = "GET /regras-catalogo devolve entradas com código, versão, tipo, declaração, hash e _links")]
    public async Task Listar_DevolveARepresentacaoCompleta()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        using JsonDocument doc = await ListarAsync(client, "?limit=5");

        ConferirRepresentacao(doc.RootElement.EnumerateArray().First());
    }

    private static void ConferirRepresentacao(JsonElement regra)
    {
        regra.GetProperty("codigo").GetString().Should().NotBeNullOrWhiteSpace();
        regra.GetProperty("versao").GetString().Should().NotBeNullOrWhiteSpace();
        regra.GetProperty("tipo").GetProperty("codigo").GetString().Should().NotBeNullOrWhiteSpace();
        regra.GetProperty("hash").GetString().Should().HaveLength(64);
        regra.GetProperty("baseLegal").GetString().Should().NotBeNull();
        regra.GetProperty("declaracaoDaRegra").ValueKind.Should().NotBe(JsonValueKind.String);
        regra.GetProperty("invariantes").ValueKind.Should().NotBe(JsonValueKind.String);
        regra.GetProperty("_links").GetProperty("self").GetString().Should().Contain("/versoes/");
    }

    /// <summary>
    /// O rol chega ao cliente como campo tipado, não como leitura de dentro de
    /// <c>declaracaoDaRegra</c> — o esquema é aberto por contrato, e ler uma chave nomeada de dentro
    /// dele criaria acoplamento que nenhum gate protege.
    /// </summary>
    [Fact(DisplayName = "modalidadesAdmitidas: rol fechado como array tipado, rol aberto como null")]
    public async Task Listar_ExpoeModalidadesAdmitidasTipado()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        using JsonDocument doc = await ListarAsync(
            client, $"?tipo={CodigoDeContratoExtensions.Codigo(TipoRegra.RegraDistribuicaoVagas)}&limit=10");

        ConferirModalidadesAdmitidas(doc.RootElement);
    }

    private static void ConferirModalidadesAdmitidas(JsonElement resultado)
    {
        JsonElement[] regras = [.. resultado.EnumerateArray()];

        JsonElement psiq = regras.Single(r => r.GetProperty("codigo").GetString() == Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.PorAcrescimoIndigenaEQuilombola));
        JsonElement modalidadesPsiq = psiq.GetProperty("modalidadesAdmitidas");
        modalidadesPsiq.ValueKind.Should().Be(JsonValueKind.Array);
        modalidadesPsiq.EnumerateArray().Select(m => m.GetString())
            .Should().BeEquivalentTo(["AC_I", "AC_Q"]);

        JsonElement institucional = regras.Single(r => r.GetProperty("codigo").GetString() == Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.Institucional));
        institucional.GetProperty("modalidadesAdmitidas").ValueKind.Should().Be(
            JsonValueKind.Null, "rol aberto — a regra institucional não restringe o conjunto");
    }

    [Fact(DisplayName = "ramoDaDistribuicao: a regra de distribuição diz o ramo do quadro; regra de outro tipo vem com null")]
    public async Task Listar_ExpoeORamoDaDistribuicao()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        using JsonDocument distribuicao = await ListarAsync(
            client, $"?tipo={CodigoDeContratoExtensions.Codigo(TipoRegra.RegraDistribuicaoVagas)}&limit=10");
        using JsonDocument desempate = await ListarAsync(client, $"?tipo={CodigoDeContratoExtensions.Codigo(TipoRegra.CriterioDesempate)}");

        ConferirRamosDeDistribuicao(distribuicao.RootElement);
        desempate.RootElement.EnumerateArray()
            .Should().AllSatisfy(r => r.GetProperty("ramoDaDistribuicao").ValueKind.Should().Be(JsonValueKind.Null));
    }

    private static void ConferirRamosDeDistribuicao(JsonElement resultado)
    {
        Dictionary<string, string?> ramoPorRegra = resultado.EnumerateArray().ToDictionary(
            static r => r.GetProperty("codigo").GetString()!, static r => r.GetProperty("ramoDaDistribuicao").GetString(), StringComparer.Ordinal);
        ramoPorRegra.Values.Should().AllSatisfy(static ramo => ramo.Should().NotBeNull("toda regra de distribuição pertence a um dos dois ramos"));
        ramoPorRegra[Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.Lei12711)].Should().Be("LEI_DE_COTAS");
        ramoPorRegra[Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia)].Should().Be("LEI_DE_COTAS");
        ramoPorRegra[Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.Institucional)].Should().Be("QUADRO_FIXADO_NO_EDITAL");
        ramoPorRegra[Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.PorAcrescimoIndigenaEQuilombola)].Should().Be("QUADRO_FIXADO_NO_EDITAL");
        ramoPorRegra[Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(RegraDeDistribuicaoDeVagas.ComAmplaConcorrenciaEPessoaComDeficiencia)].Should().Be("QUADRO_FIXADO_NO_EDITAL");
    }

    [Fact(DisplayName = "O filtro aceita o mesmo código de tipo que a resposta devolve — quem relê um valor da API e o usa como filtro é atendido")]
    public async Task Listar_FiltroAceitaOCodigoQueARespostaDevolve()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        using JsonDocument doc = await ListarAsync(client, $"?tipo={CodigoDeContratoExtensions.Codigo(TipoRegra.CriterioDesempate)}");

        doc.RootElement.EnumerateArray().Should().NotBeEmpty();
        doc.RootElement.EnumerateArray()
            .Should().AllSatisfy(r => r.GetProperty("tipo").GetProperty("codigo").GetString()
                .Should().Be(CodigoDeContratoExtensions.Codigo(TipoRegra.CriterioDesempate)));
    }

    [Fact]
    public async Task Listar_PreenchimentoDasVagas_ExpoeVersoesERotuloDoMomento()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using JsonDocument ocupacao = await ListarAsync(client, "?tipo=REGRA_OCUPACAO_VAGAS&limit=100");
        using JsonDocument momento = await ListarAsync(client, "?tipo=REGRA_MOMENTO_REMANEJAMENTO&limit=100");
        ocupacao.RootElement.EnumerateArray()
            .Where(regra => regra.GetProperty("codigo").GetString() == "OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA")
            .Select(regra => regra.GetProperty("versao").GetString()).Should().BeEquivalentTo("v1", "v2");
        momento.RootElement.EnumerateArray().Select(static regra => (regra.GetProperty("codigo").GetString(), regra.GetProperty("rotulo").GetString()))
            .Should().BeEquivalentTo([("REMANEJAMENTO_NA_HORA", "Na hora"), ("REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO", "Depois da 2ª opção")]);
    }

    [Fact(DisplayName = "Tipo desconhecido recusa com 400, em vez de devolver lista vazia como se não houvesse regra daquele tipo")]
    public async Task Listar_TipoDesconhecido_Recusa()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Autenticada(HttpMethod.Get, $"{Rota}?tipo=regra_inventada");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest,
            "lista vazia diria 'não há regra desse tipo' a quem, na verdade, escreveu um tipo que não existe");
        using JsonDocument problema = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.regra_catalogo.filtro_de_tipo_invalido");
    }

    [Fact(DisplayName = "GET por (codigo, versao) devolve a definição com o mesmo hash que a listagem publica")]
    public async Task Obter_PorIdentidade_DevolveAMesmaDefinicao()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using JsonDocument lista = await ListarAsync(client, "?limit=1");
        JsonElement esperada = lista.RootElement.EnumerateArray().First();
        string codigo = esperada.GetProperty("codigo").GetString()!;
        string versao = esperada.GetProperty("versao").GetString()!;

        using HttpRequestMessage request = Autenticada(HttpMethod.Get, $"{Rota}/{Uri.EscapeDataString(codigo)}/versoes/{versao}");
        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument detalhe = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        detalhe.RootElement.GetProperty("hash").GetString()
            .Should().Be(esperada.GetProperty("hash").GetString());
    }

    [Fact(DisplayName = "Versão inexistente de um código conhecido responde 404 com ProblemDetails canônico")]
    public async Task Obter_VersaoInexistente_Retorna404()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using JsonDocument lista = await ListarAsync(client, "?limit=1");
        string codigo = lista.RootElement.EnumerateArray().First().GetProperty("codigo").GetString()!;

        using HttpRequestMessage request = Autenticada(HttpMethod.Get, $"{Rota}/{Uri.EscapeDataString(codigo)}/versoes/v999");
        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using JsonDocument problema = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.regra_catalogo.nao_encontrada");
    }

    [Fact(DisplayName = "Leitura sem autenticação é recusada — o catálogo exige a permissão de consultar")]
    public async Task Listar_SemAutenticacao_Recusa()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri(Rota, UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Catálogo seed-governado não tem rota de escrita — evoluir uma regra é publicar versão nova por migration")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Catalogo_NaoTemRotaDeEscrita(string verbo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Autenticada(new HttpMethod(verbo), Rota);
        if (verbo != "DELETE")
        {
            request.Content = JsonContent.Create(new { codigo = "X", versao = "v1" });
        }

        HttpResponseMessage response = await client.SendAsync(request);

        // 405 é a resposta de quem tem a rota e não o verbo. Um 401/403 aqui significaria que a
        // rota de escrita existe e só está protegida — e uma proteção se afrouxa.
        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }
}
