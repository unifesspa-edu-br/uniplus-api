namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Smoke dos endpoints somente-leitura do catálogo <c>dados_do_candidato</c>
/// (UNI-REQ-0077, ADR-0111) com Wolverine contra Postgres efêmero: routing, vendor
/// media type, resolução do leitor cross-módulo via DI ponta-a-ponta, e 404 por
/// chave natural inexistente.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DadoCandidatoEndpointTests
{
    private readonly ConfiguracaoEndpointFixture _fixture;

    public DadoCandidatoEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "GET /api/configuracao/dados-candidato retorna 200 com vendor MIME e os dados de sistema")]
    public async Task Listar_Retorna200ComOsDadosDeSistema()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/vnd.uniplus.dado-candidato.v1+json");
        using JsonDocument corpo = await LerAsync(response);
        corpo.RootElement.EnumerateArray().Should().OnlyContain(static item =>
            item.GetProperty("dado").GetProperty("dependencias").ValueKind == JsonValueKind.Array);
        List<DadoCandidatoView> dados = [.. corpo.RootElement.EnumerateArray().Select(Dado)];
        // O catálogo é compartilhado pela coleção, e outros testes cadastram dados do administrador:
        // confere os dados de sistema, não a contagem total.
        dados.Select(f => f.Codigo).Should().Contain(DadoCandidatoSeed.Itens.Select(i => i.Codigo));
        dados.Select(f => f.Codigo).Should().BeInAscendingOrder(StringComparer.Ordinal);
        dados.Should().Contain(f => f.Codigo == "MODALIDADE" && f.CardinalidadeValor == QuantidadeDeValores.VariosValores && f.ValoresDominio == null);
    }

    [Fact(DisplayName = "GET /api/configuracao/dados-candidato/{codigo} resolve pela chave natural")]
    public async Task ObterPorCodigo_Resolve()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato/COR_RACA");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpo = await LerAsync(response);
        DadoCandidatoView dado = Dado(corpo.RootElement);
        dado.Codigo.Should().Be("COR_RACA");
        dado.DominioValor.Should().Be(TipoDoDado.Opcao);
        // A view projeta os códigos dos valores declarados em ValoresDominio, que o consumidor
        // cross-módulo (PredicadoDnfValidador) usa como domínio do categórico estático.
        dado.ValoresDominio.Should().Contain("PRETA");
        dado.ValoresDominioDeclarados.Should().NotBeNull().And.Contain(v => v.Codigo == "PRETA");
    }

    [Fact]
    public async Task ObterPorCodigo_DadoCalculado_DevolveDependenciasDiretas()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato/MAIOR_IDADE_MEMBRO_FAMILIA");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpo = await LerAsync(response);
        corpo.RootElement.GetProperty("dado").GetProperty("dependencias").EnumerateArray()
            .Select(static item => item.GetString()).Should().Equal("IDADE_MEMBRO_FAMILIA");
    }

    [Theory]
    [InlineData("EGRESSO_ESCOLA_PUBLICA", "FORMA_CONCLUSAO_EM", "ONDE_CURSOU_EM")]
    [InlineData("OPTOU_PELAS_COTAS_DA_LEI", "EGRESSO_ESCOLA_PUBLICA", "CONCORRER_EP")]
    public async Task ListarEObterPorCodigo_CalculadoPorRegra_DevolvemDadosCitados(string codigo, string primeiro, string segundo)
    {
        using HttpResponseMessage lista = await GetAsync("/api/configuracao/dados-candidato");
        using HttpResponseMessage consulta = await GetAsync($"/api/configuracao/dados-candidato/{codigo}");
        lista.StatusCode.Should().Be(HttpStatusCode.OK);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpoLista = await LerAsync(lista);
        using JsonDocument corpoConsulta = await LerAsync(consulta);
        DadoCandidatoView listado = corpoLista.RootElement.EnumerateArray().Select(Dado).Single(d => d.Codigo == codigo);
        DadoCandidatoView consultado = Dado(corpoConsulta.RootElement);
        listado.Dependencias.Should().BeEquivalentTo(primeiro, segundo);
        consultado.Dependencias.Should().Equal(listado.Dependencias);
    }

    [Fact]
    public async Task ObterPorCodigo_DadoColetado_DevolveListaVazia()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato/COR_RACA");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpo = await LerAsync(response);
        corpo.RootElement.GetProperty("dado").GetProperty("dependencias").GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "GET /api/configuracao/dados-candidato/{codigo} devolve os operadores do dado, na ordem da tela e com o rótulo da cardinalidade")]
    public async Task ObterPorCodigo_DevolveOsOperadoresAdmitidos()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato/COR_RACA");

        using JsonDocument corpo = await LerAsync(response);
        JsonElement[] operadores = [.. corpo.RootElement.GetProperty("operadoresAdmitidos").EnumerateArray()];
        operadores.Select(static o => o.GetProperty("codigo").GetString()).Should().Equal("IGUAL", "DIFERENTE", "ALGUM_DE", "NENHUM_DE");
        operadores.Select(static o => o.GetProperty("rotulo").GetString())
            .Should().Equal("é igual a", "é diferente de", "é um de", "não é nenhum de");
    }

    [Fact(DisplayName = "GET /api/configuracao/dados-candidato devolve lista vazia de operadores para o dado que nenhuma regra cita")]
    public async Task Listar_DadoDeTexto_DevolveOperadoresVazios()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato");

        using JsonDocument corpo = await LerAsync(response);
        corpo.RootElement.EnumerateArray().Should().Contain(static item =>
            item.GetProperty("dado").GetProperty("dominio").GetProperty("codigo").GetString() == "TEXTO"
            && item.GetProperty("operadoresAdmitidos").GetArrayLength() == 0);
    }

    [Fact(DisplayName = "GET /api/configuracao/dados-candidato/{codigo} retorna 404 para código inexistente")]
    public async Task ObterPorCodigo_Inexistente_Retorna404()
    {
        using HttpResponseMessage response = await GetAsync("/api/configuracao/dados-candidato/NAO_EXISTE");

        await RespostaDeNaoEncontrado.ConferirAsync(response, "uniplus.configuracao.dado_candidato.nao_encontrado");
    }

    private static readonly JsonSerializerOptions OpcoesDaResposta = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static DadoCandidatoView Dado(JsonElement item) =>
        item.GetProperty("dado").Deserialize<DadoCandidatoView>(OpcoesDaResposta)!;

    private static async Task<JsonDocument> LerAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private async Task<HttpResponseMessage> GetAsync(string caminho)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        return await client.GetAsync(new Uri(caminho, UriKind.Relative));
    }
}
