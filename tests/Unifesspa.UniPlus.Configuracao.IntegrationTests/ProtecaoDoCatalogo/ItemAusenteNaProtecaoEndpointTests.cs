namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ProtecaoDoCatalogo;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

/// <summary>
/// O identificador do item omitido ou nulo na decisão, na manifestação e em cada item da solicitação é recusado com 422 e o
/// código genérico de obrigatório, no campo do item, junto das demais recusas; o informado que não existe segue
/// recusado como não encontrado, e a falta de permissão continua antes da conferência do corpo.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ItemAusenteNaProtecaoEndpointTests : ManifestacaoDaProtecaoTestBase
{
    public ItemAusenteNaProtecaoEndpointTests(ConfiguracaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    private static object CorpoDeDecisao(string cadastro, Guid? itemId, string decisao = "APROVACAO", bool omitirItem = false) =>
        omitirItem
            ? new { cadastro, decisao, classificacaoProtecao = "INTERNO", hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL", finalidadeTratamento = "Cumprir a obrigação legal.", ciclo = 1, manifestacoesNoCiclo = 0 }
            : new { cadastro, itemId, decisao, classificacaoProtecao = "INTERNO", hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL", finalidadeTratamento = "Cumprir a obrigação legal.", ciclo = 1, manifestacoesNoCiclo = 0 };

    private static async Task<string?[]> CamposRecusadosAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        return [.. problema.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())];
    }

    [Theory(DisplayName = "Decidir sem o identificador do item, omitido ou nulo, é recusado com 422 no campo itemId")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decidir_ItemSemIdentificador_Retorna422(bool omitido)
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, Base, Betina, CorpoDeDecisao("TIPO_DOCUMENTO", null, omitirItem: omitido));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "itemId");
    }

    [Fact(DisplayName = "Decidir sem o identificador do item e com decisão inválida devolve as duas recusas na mesma resposta")]
    public async Task Decidir_ItemSemIdentificadorEDecisaoInvalida_AcumulaAsDuas()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, Base, Betina, CorpoDeDecisao("TIPO_DOCUMENTO", null, decisao: "TALVEZ"));

        (await CamposRecusadosAsync(resposta)).Should().Equal("itemId", "decisao");
    }

    [Fact(DisplayName = "Decidir sobre um item que não existe segue recusado como não encontrado")]
    public async Task Decidir_ItemInexistente_Retorna404()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, Base, Betina, CorpoDeDecisao("TIPO_DOCUMENTO", Guid.CreateVersion7()));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Quem não tem a permissão de decidir recebe a recusa de acesso antes de o corpo ser conferido")]
    public async Task Decidir_SemPermissao_RecusaAntesDoCorpo()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, Base, Isabella, CorpoDeDecisao("TIPO_DOCUMENTO", null, omitirItem: true));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "Registrar manifestação sem o identificador do item, omitido ou nulo, é recusado com 422 no campo itemId")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Manifestar_ItemSemIdentificador_Retorna422(bool omitido)
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        object corpo = omitido
            ? new { cadastro = "TIPO_DOCUMENTO", ciclo = 1, parecer = "RECOMENDA_APROVACAO" }
            : new { cadastro = "TIPO_DOCUMENTO", itemId = (Guid?)null, ciclo = 1, parecer = "RECOMENDA_APROVACAO" };

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, $"{Base}/manifestacoes", Kevin, corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "itemId");
    }

    [Fact(DisplayName = "Registrar manifestação sem o identificador do item e sem o ciclo devolve as duas recusas juntas")]
    public async Task Manifestar_ItemSemIdentificadorESemCiclo_AcumulaAsDuas()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await Enviar(
            client, HttpMethod.Post, $"{Base}/manifestacoes", Kevin, new { cadastro = "TIPO_DOCUMENTO", parecer = "RECOMENDA_APROVACAO" });

        (await CamposRecusadosAsync(resposta)).Should().Equal("itemId", "ciclo");
    }

    [Fact(DisplayName = "Registrar manifestação sobre um item que não existe segue recusado como não encontrado")]
    public async Task Manifestar_ItemInexistente_Retorna404()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ManifestarAsync(client, Kevin, "TIPO_DOCUMENTO", Guid.CreateVersion7(), "RECOMENDA_APROVACAO", texto: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Solicitar aprovação com item sem identificador recusa itens[i].id, só dos itens que faltam")]
    public async Task Solicitar_ItemSemIdentificador_Retorna422NaPosicao()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid presente = await CadastrarTipoAsync(client, $"{Marca()} Laudo médico complementar");
        object corpo = new { itens = new object[] { new { cadastro = "TIPO_DOCUMENTO", id = presente }, new { cadastro = "TIPO_DOCUMENTO" }, new { cadastro = "DADO_DO_CANDIDATO", id = (Guid?)null } } };

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, $"{Base}/solicitacoes", Isabella, corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(resposta, "itens[1].id", "itens[2].id");
    }

    [Fact(DisplayName = "Solicitar aprovação com item sem cadastro e sem identificador recusa os dois campos do item")]
    public async Task Solicitar_ItemSemCadastroESemIdentificador_AcumulaAsDuas()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await Enviar(client, HttpMethod.Post, $"{Base}/solicitacoes", Isabella, new { itens = new object[] { new { } } });

        (await CamposRecusadosAsync(resposta)).Should().Equal("itens[0].cadastro", "itens[0].id");
    }

    [Fact(DisplayName = "Solicitar aprovação de item que não existe segue recusado como item não pendente")]
    public async Task Solicitar_ItemInexistente_ContinuaRecusado()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await SolicitarAsync(client, Isabella, "TIPO_DOCUMENTO", Guid.CreateVersion7());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await CamposRecusadosAsync(resposta)).Should().Equal("itens[0].id");
    }
}
