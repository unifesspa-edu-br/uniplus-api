namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;
using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModelosParaTeste;

/// <summary>
/// A resposta traz o código com o rótulo, mas a escrita aceita só o código: o objeto com código e rótulo no lugar do
/// código é corpo que não pode ser lido e volta como 400, sem repetir o valor enviado; o código desconhecido, em texto,
/// continua recusa de conteúdo com 422 no campo do código.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ObjetoNoLugarDoCodigoEndpointTests
{
    private const string Avaliacoes = "/api/configuracao/admin/avaliacoes-de-formulario";
    private const string ObrigatoriedadeInvalida = "uniplus.formulario_portavel.obrigatoriedade_invalida";
    private const string CorpoIlegivel = "uniplus.requisicao.malformada";
    private const string TipoDeCampoInvalido = "uniplus.item_formulario.tipo_de_campo_invalido";
    private const string ValorFicticio = "CODIGO_FICTICIO_DE_TESTE";

    private readonly ConfiguracaoEndpointFixture _fixture;

    public ObjetoNoLugarDoCodigoEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A simulação sem cadastro recusa com 400 o objeto de código e rótulo no lugar do tipo da obrigatoriedade, sem repetir o valor")]
    public async Task Simulacao_ObjetoNoLugarDoTipoDaObrigatoriedade_Retorna400()
    {
        object tipo = new { codigo = ValorFicticio, rotulo = "Rótulo de teste" };

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Avaliacoes, CorpoDaSimulacao(tipo));

        await ConferirCorpoIlegivelAsync(resposta);
    }

    [Fact(DisplayName = "A simulação sem cadastro recusa com 422 o tipo da obrigatoriedade desconhecido em texto, no campo do tipo, sem repetir o valor")]
    public async Task Simulacao_TipoDaObrigatoriedadeDesconhecidoEmTexto_Retorna422NoCampoDoTipo()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Avaliacoes, CorpoDaSimulacao(ValorFicticio));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("paginas[0].itens[0].regras.obrigatoriedade").And.Contain(ObrigatoriedadeInvalida).And.NotContain(ValorFicticio);
    }

    [Fact(DisplayName = "O cadastro do modelo recusa com 400 o objeto de código e rótulo no lugar do tipo de campo, sem repetir o valor")]
    public async Task CadastroDoModelo_ObjetoNoLugarDoTipoDeCampo_Retorna400()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode modelo = ComTipoDeCampoDoPrimeiroItem(JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!, ObjetoDeCodigoERotulo());

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);

        await ConferirCorpoIlegivelAsync(resposta);
    }

    [Fact(DisplayName = "A edição do modelo recusa com 400 o objeto de código e rótulo no lugar do tipo de campo e não altera o modelo")]
    public async Task EdicaoDoModelo_ObjetoNoLugarDoTipoDeCampo_Retorna400ESemAlterar()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = await CriarAsync(client, Habilitacao(CodigoUnico()));
        JsonObject antes = await ObterAsync(client, id);
        JsonNode conteudo = ConteudoDeEscritaComTipoDeCampo(ObjetoDeCodigoERotulo());

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}", EdicaoSemConversao("Habilitação", conteudo));

        await ConferirCorpoIlegivelAsync(resposta);
        JsonNode.DeepEquals(await ObterAsync(client, id), antes).Should().BeTrue();
    }

    [Fact(DisplayName = "A edição do modelo recusa com 422 o tipo de campo desconhecido em texto, no campo do tipo, sem repetir o valor")]
    public async Task EdicaoDoModelo_TipoDeCampoDesconhecidoEmTexto_Retorna422()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = await CriarAsync(client, Habilitacao(CodigoUnico()));
        JsonNode conteudo = ConteudoDeEscritaComTipoDeCampo(JsonValue.Create(ValorFicticio));

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}", Edicao("Habilitação", conteudo));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("conteudo.itens[0].apresentacao.tipoDeCampo").And.Contain(TipoDeCampoInvalido).And.NotContain(ValorFicticio);
    }

    private static async Task ConferirCorpoIlegivelAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(CorpoIlegivel);
        corpo.Should().NotContain(ValorFicticio);
    }

    // Edicao converte objeto em código; aqui o objeto precisa chegar intacto ao servidor.
    private static object EdicaoSemConversao(string nome, JsonNode conteudo) =>
        new { descritivo = new { nome, descricao = (string?)null, tipoProcessoCodigo = (string?)null }, conteudo };

    private static JsonObject ObjetoDeCodigoERotulo() => new JsonObject { ["codigo"] = ValorFicticio, ["rotulo"] = "Rótulo de teste" };

    private static JsonNode ConteudoDeEscritaComTipoDeCampo(JsonNode tipoDeCampo) =>
        ComTipoDeCampoDoPrimeiroItem(JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!, tipoDeCampo)["conteudo"]!;

    private static JsonNode ComTipoDeCampoDoPrimeiroItem(JsonNode corpo, JsonNode tipoDeCampo)
    {
        corpo["conteudo"]!["itens"]![0]!["apresentacao"]!["tipoDeCampo"] = tipoDeCampo;
        return corpo;
    }

    private static object CorpoDaSimulacao(object tipoDaObrigatoriedade) => new
    {
        regras = new
        {
            paginas = new object[] { new { codigo = "DADOS", exibicao = (object?)null, itens = new object[] { Item(tipoDaObrigatoriedade) }, grupos = Array.Empty<object>() } },
            termos = Array.Empty<object>(),
            derivacoes = Array.Empty<object>(),
            agregados = Array.Empty<object>(),
        },
        respostas = new Dictionary<string, object>(),
    };

    private static object Item(object tipoDaObrigatoriedade) => new
    {
        fatoCodigo = "PRIMEIRO",
        regras = new
        {
            exibicao = (object?)null,
            obrigatoriedade = new { tipo = tipoDaObrigatoriedade, predicado = (object?)null },
            restricoes = Array.Empty<object>(),
            impedimento = (object?)null,
        },
        oferta = (object?)null,
        formato = (object?)null,
    };
}
