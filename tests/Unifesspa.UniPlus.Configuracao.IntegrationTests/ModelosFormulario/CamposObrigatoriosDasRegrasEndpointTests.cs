namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;
using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModelosParaTeste;

/// <summary>
/// Os campos obrigatórios das regras do formulário que chega de fora (avaliação sem cadastro) e do conteúdo do modelo: ausente
/// ou nulo é recusado com 422, no próprio campo e junto das demais recusas, e nunca com 400 nem com erro interno. Vale também
/// para o valor da condição, que não pode faltar em nenhum operador.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class CamposObrigatoriosDasRegrasEndpointTests
{
    private const string Avaliacoes = "/api/configuracao/admin/avaliacoes-de-formulario";
    private const string Obrigatorio = RecusaDeCampoObrigatorioNoDominio.Code;
    private const string OcorrenciasObrigatorias = "uniplus.grupo_formulario.ocorrencias_obrigatorias";

    private const string Item = """
        { "dadoCodigo": "RENDA", "regras": { "exibicao": null, "obrigatoriedade": { "tipo": "NUNCA" },
          "restricoes": [{ "tipo": "OPCOES_PERMITIDAS", "entradas": [{ "valores": ["A"], "quando": null }] }], "impedimento": null } }
        """;

    private const string Subitem = """{ "dadoCodigo": "NOME", "regras": { "obrigatoriedade": { "tipo": "NUNCA" } } }""";

    private const string Grupo = $$"""
        { "codigo": "FAMILIA", "ocorrencias": { "minimo": 0, "incluiCandidato": false },
          "regras": { "exibicao": null, "obrigatoriedade": { "tipo": "NUNCA" } }, "subitens": [{{Subitem}}] }
        """;

    private const string Regras = $$"""
        {
          "paginas": [{ "codigo": "DADOS", "exibicao": null, "itens": [{{Item}}], "grupos": [{{Grupo}}] }],
          "termos": [{ "codigo": "TERMO", "regras": { "exibicao": null, "obrigatoriedade": { "tipo": "NUNCA" } } }],
          "derivacoes": [{ "dadoCodigo": "DERIVADO", "booleano": true, "regras": [{ "quando": [] }] }],
          "agregados": []
        }
        """;

    private static readonly (string Caminho, string Codigo)[] CamposDasRegras =
    [
        ("paginas[0].itens", Obrigatorio),
        ("paginas[0].grupos", Obrigatorio),
        ("paginas[0].itens[0].regras", Obrigatorio),
        ("paginas[0].itens[0].regras.restricoes[0].entradas[0].valores", Obrigatorio),
        ("paginas[0].grupos[0].ocorrencias", OcorrenciasObrigatorias),
        ("paginas[0].grupos[0].ocorrencias.minimo", OcorrenciasObrigatorias),
        ("paginas[0].grupos[0].ocorrencias.incluiCandidato", OcorrenciasObrigatorias),
        ("paginas[0].grupos[0].regras", Obrigatorio),
        ("paginas[0].grupos[0].subitens", Obrigatorio),
        ("termos[0].regras", Obrigatorio),
        ("derivacoes[0].regras[0].quando", Obrigatorio),
    ];

    private static readonly string[] ListasDoConteudo = ["itens", "termos", "pressupostos", "grupos"];

    private readonly ConfiguracaoEndpointFixture _fixture;

    public CamposObrigatoriosDasRegrasEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    public static TheoryData<string, string, bool> CamposDoFormularioDeFora => ComAusenteENulo(CamposDasRegras);

    public static TheoryData<string, bool> ListasObrigatorias => ComAusenteENulo(ListasDoConteudo);

    public static TheoryData<string, bool> OperadoresSemValor => ComAusenteENulo(["IGUAL", "ALGUM_DE"]);

    [Fact(DisplayName = "O formulário de fora completo é avaliado, para a recusa dos demais testes ser só do campo que falta")]
    public async Task Avaliar_FormularioCompleto_Aceito()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Avaliacoes, Corpo(JsonNode.Parse(Regras)!));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "O campo obrigatório ausente ou nulo no formulário de fora é recusado com 422 no próprio campo")]
    [MemberData(nameof(CamposDoFormularioDeFora))]
    public async Task Avaliar_CampoObrigatorioAusenteOuNulo_Recusa422NoCampo(string caminho, string codigo, bool nulo)
    {
        ArgumentNullException.ThrowIfNull(caminho);
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode regras = JsonNode.Parse(Regras)!;
        Alterar(regras, caminho, nulo);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Avaliacoes, Corpo(regras));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, (caminho, codigo));
    }

    [Theory(DisplayName = "O campo obrigatório ausente ou nulo no formulário de fora sai junto das demais recusas")]
    [MemberData(nameof(CamposDoFormularioDeFora))]
    public async Task Avaliar_CampoObrigatorioAusenteOuNuloEOutraRecusa_SaemJuntos(string caminho, string codigo, bool nulo)
    {
        ArgumentNullException.ThrowIfNull(caminho);
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode regras = JsonNode.Parse(Regras)!;
        Alterar(regras, caminho, nulo);
        regras["agregados"] = new JsonArray(JsonValue.Create<string?>(null));

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Avaliacoes, Corpo(regras));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        Recusas(corpo).Should().Contain((caminho, codigo)).And.Contain(recusa => recusa.Campo == "agregados[0]");
    }

    [Theory(DisplayName = "O valor da condição ausente ou nulo no formulário de fora é recusado com 422 no campo valor, nunca com erro interno")]
    [MemberData(nameof(OperadoresSemValor))]
    public async Task Avaliar_CondicaoSemValor_Recusa422NoCampoValor(string operador, bool nulo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode regras = JsonNode.Parse(Regras)!;
        regras["paginas"]![0]!["itens"]![0]!["regras"]!["exibicao"] = CondicaoSemValor(operador, nulo);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Avaliacoes, Corpo(regras));

        await ConferirRecusaDoValorAsync(resposta);
    }

    [Theory(DisplayName = "O valor da condição ausente ou nulo no conteúdo do modelo é recusado com 422 no campo valor, nunca com erro interno")]
    [MemberData(nameof(OperadoresSemValor))]
    public async Task CriarModelo_CondicaoSemValor_Recusa422NoCampoValor(string operador, bool nulo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode modelo = JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!;
        modelo["conteudo"]!["itens"]![1]!["regras"]!["exibicao"] = CondicaoSemValor(operador, nulo);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);

        await ConferirRecusaDoValorAsync(resposta);
    }

    [Theory(DisplayName = "Ao criar o modelo, a lista do conteúdo ausente ou nula é recusada com 422 no campo dela")]
    [MemberData(nameof(ListasObrigatorias))]
    public async Task CriarModelo_ListaAusenteOuNula_Recusa422NoCampo(string lista, bool nulo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode modelo = JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!;
        Alterar(modelo, $"conteudo.{lista}", nulo);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, $"conteudo.{lista}");
    }

    [Theory(DisplayName = "Ao criar o modelo, as listas ausentes ou nulas saem juntas, na ordem do conteúdo")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CriarModelo_DuasListasAusentesOuNulas_SaemJuntas(bool nulo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode modelo = JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!;
        Alterar(modelo, "conteudo.termos", nulo);
        Alterar(modelo, "conteudo.grupos", nulo);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(resposta, "conteudo.termos", "conteudo.grupos");
    }

    [Theory(DisplayName = "Ao atualizar o modelo, a lista do conteúdo ausente ou nula é recusada com 422 no campo dela")]
    [MemberData(nameof(ListasObrigatorias))]
    public async Task AtualizarModelo_ListaAusenteOuNula_Recusa422NoCampo(string lista, bool nulo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode modelo = JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!;
        Guid id = await CriarAsync(client, modelo);
        JsonNode edicao = new JsonObject { ["descritivo"] = modelo["descritivo"]!.DeepClone(), ["conteudo"] = modelo["conteudo"]!.DeepClone() };
        Alterar(edicao, $"conteudo.{lista}", nulo);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}", edicao);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, $"conteudo.{lista}");
    }

    [Fact(DisplayName = "As listas de termos, pressupostos e grupos vazias declaram nenhum, e o modelo é gravado")]
    public async Task CriarModelo_ListasDeTermosPressupostosEGruposVazias_Aceito()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, Habilitacao(CodigoUnico()));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaDoValorAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        Recusas(corpo).Should().ContainSingle(recusa => recusa.Campo!.EndsWith(".valor", StringComparison.Ordinal) && recusa.Codigo == Obrigatorio);
    }

    private static List<(string? Campo, string? Codigo)> Recusas(string corpo)
    {
        using JsonDocument problema = JsonDocument.Parse(corpo);
        return [.. problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))];
    }

    private static object Corpo(JsonNode regras) => new { regras, respostas = new Dictionary<string, object>() };

    private static JsonArray CondicaoSemValor(string operador, bool nulo)
    {
        JsonObject condicao = new() { ["dado"] = "COR_RACA", ["operador"] = operador };
        if (nulo)
        {
            condicao["valor"] = null;
        }

        return new JsonArray(new JsonArray(condicao));
    }

    /// <summary>Tira o campo do caminho do corpo (ausente) ou o torna nulo; o caminho tem as chaves separadas por ponto e a posição de uma lista entre colchetes.</summary>
    private static void Alterar(JsonNode raiz, string caminho, bool nulo)
    {
        string[] chaves = caminho.Split('.');
        JsonObject dono = chaves[..^1].Aggregate(raiz, Descer).AsObject();
        if (nulo)
        {
            dono[chaves[^1]] = null;
        }
        else
        {
            dono.Remove(chaves[^1]);
        }
    }

    private static JsonNode Descer(JsonNode no, string passo)
    {
        int abre = passo.IndexOf('[', StringComparison.Ordinal);
        return abre < 0
            ? no[passo]!
            : no[passo[..abre]]![int.Parse(passo[(abre + 1)..^1], System.Globalization.CultureInfo.InvariantCulture)]!;
    }

    private static TheoryData<string, string, bool> ComAusenteENulo((string Caminho, string Codigo)[] campos)
    {
        TheoryData<string, string, bool> dados = [];
        foreach ((string caminho, string codigo) in campos)
        {
            dados.Add(caminho, codigo, false);
            dados.Add(caminho, codigo, true);
        }

        return dados;
    }

    private static TheoryData<string, bool> ComAusenteENulo(string[] valores)
    {
        TheoryData<string, bool> dados = [];
        foreach (string valor in valores)
        {
            dados.Add(valor, false);
            dados.Add(valor, true);
        }

        return dados;
    }
}
