namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ProtecaoDoCatalogo;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// A manifestação técnica do Gestor de proteção de dados na proteção do catálogo de tipos de documento e de dados do candidato
/// pelo host real (UNI-REQ-0373, ADR-0163): quem tem a permissão de se manifestar registra o parecer num item com
/// aprovação solicitada, sem decidir.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ManifestacaoDaProtecaoEndpointTests : ManifestacaoDaProtecaoTestBase
{
    public ManifestacaoDaProtecaoEndpointTests(ConfiguracaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    [Theory(DisplayName = "O Gestor de proteção de dados se manifesta no item solicitado, o detalhe mostra a vigente e o item continua solicitado")]
    [InlineData("TIPO_DOCUMENTO")]
    [InlineData("DADO_DO_CANDIDATO")]
    public async Task Manifestar_ItemSolicitado_204(string cadastro)
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, cadastro);

        (await ManifestarAsync(client, Kevin, cadastro, id, "RECOMENDA_NAO_USO", "O laudo revela condição de saúde.")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        JsonElement detalhe = await DetalheAsync(client, cadastro, id);
        JsonElement aprovacao = detalhe.GetProperty("aprovacao");
        (aprovacao.GetProperty("situacao").GetProperty("codigo").GetString(), aprovacao.GetProperty("ciclo").GetInt32(), aprovacao.GetProperty("manifestacaoDesfavoravel").GetBoolean())
            .Should().Be(("SOLICITADA", 1, true));
        detalhe.GetProperty("manifestacoesVigentes").EnumerateArray().Select(m => (m.GetProperty("parecer").GetString(), m.GetProperty("autorNome").GetString()))
            .Should().Equal(("RECOMENDA_NAO_USO", Kevin.Nome));
    }

    [Fact(DisplayName = "A forma inválida sai num único lote: parecer fora do vocabulário, ciclo ausente e cadastro inválido")]
    public async Task Manifestar_FormaInvalida_422EmLote()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ManifestarAsync(client, Kevin, "MODALIDADE", Guid.NewGuid(), "TALVEZ", ciclo: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray()
            .Select(e => e.GetProperty("field").GetString()).Should().BeEquivalentTo("cadastro", "ciclo", "parecer");
    }

    [Fact(DisplayName = "Os pareceres desfavoráveis exigem o texto, e o texto longo demais é recusado")]
    public async Task Manifestar_Texto_422()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, "TIPO_DOCUMENTO");

        HttpResponseMessage semTexto = await ManifestarAsync(client, Kevin, "TIPO_DOCUMENTO", id, "RECOMENDA_AJUSTE", texto: null);
        HttpResponseMessage longo = await ManifestarAsync(client, Kevin, "TIPO_DOCUMENTO", id, "RECOMENDA_APROVACAO", texto: new string('a', 2001));

        (await CodigoAsync(semTexto)).Should().Be("uniplus.configuracao.protecao_do_catalogo.texto_da_manifestacao_obrigatorio");
        (await CodigoAsync(longo)).Should().Be("uniplus.configuracao.protecao_do_catalogo.texto_da_manifestacao_muito_longo");
    }

    [Fact(DisplayName = "O item pendente recusa a manifestação, e o inexistente responde 404")]
    public async Task Manifestar_ItemForaDeSolicitacaoEInexistente()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid pendente = await CadastrarTipoAsync(client, $"{Marca()} Certidão de nascimento");

        HttpResponseMessage foraDeSolicitacao = await ManifestarAsync(client, Kevin, "TIPO_DOCUMENTO", pendente, "RECOMENDA_APROVACAO");
        HttpResponseMessage inexistente = await ManifestarAsync(client, Kevin, "DADO_DO_CANDIDATO", Guid.NewGuid(), "RECOMENDA_APROVACAO");

        (await CodigoAsync(foraDeSolicitacao)).Should().Be("uniplus.configuracao.protecao_do_catalogo.item_fora_de_solicitacao");
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "A manifestação com o ciclo que o item não tem responde 409 sem nova tentativa")]
    public async Task Manifestar_CicloMudou_409()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid solicitado = await SolicitadoAsync(client, "DADO_DO_CANDIDATO");

        HttpResponseMessage cicloErrado = await ManifestarAsync(client, Kevin, "DADO_DO_CANDIDATO", solicitado, "RECOMENDA_APROVACAO", ciclo: 2);

        cicloErrado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await cicloErrado.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.protecao_do_catalogo.ciclo_mudou");
        problema.TryGetProperty("retryable", out _).Should().BeFalse();
    }

    [Fact(DisplayName = "Sem Idempotency-Key a manifestação é recusada com 400")]
    public async Task Manifestar_SemChave_400()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri($"{Base}/manifestacoes", UriKind.Relative))
        {
            Content = JsonContent.Create(new { cadastro = "DADO_DO_CANDIDATO", itemId = Guid.NewGuid(), ciclo = 1, parecer = "RECOMENDA_APROVACAO" }),
        };
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Kevin.ContaId);

        (await client.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "O Representante do controlador não se manifesta, e o Gestor de proteção de dados não decide")]
    public async Task Permissoes_RepresentanteNaoSeManifestaEGestorDeProtecaoDeDadosNaoDecide()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, "TIPO_DOCUMENTO");

        HttpResponseMessage representante = await ManifestarAsync(client, Betina, "TIPO_DOCUMENTO", id, "RECOMENDA_APROVACAO");
        HttpResponseMessage gestorDeProtecaoDeDados = await DecidirComoAsync(client, Kevin, "TIPO_DOCUMENTO", id, "APROVACAO");

        representante.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        gestorDeProtecaoDeDados.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DetalheAsync(client, "TIPO_DOCUMENTO", id)).GetProperty("aprovacao").GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("SOLICITADA");
    }

    [Fact(DisplayName = "A nova manifestação da mesma pessoa substitui a vigente; a de outra pessoa coexiste")]
    public async Task Manifestar_SubstituicaoECoexistencia()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, "DADO_DO_CANDIDATO");

        (await ManifestarAsync(client, Kevin, "DADO_DO_CANDIDATO", id, "RECOMENDA_NAO_USO")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ManifestarAsync(client, Kevin, "DADO_DO_CANDIDATO", id, "RECOMENDA_APROVACAO", texto: null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ManifestarAsync(client, Lucia, "DADO_DO_CANDIDATO", id, "RECOMENDA_AJUSTE")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        JsonElement detalhe = await DetalheAsync(client, "DADO_DO_CANDIDATO", id);
        detalhe.GetProperty("manifestacoesVigentes").EnumerateArray().Select(m => (m.GetProperty("parecer").GetString(), m.GetProperty("autorNome").GetString()))
            .Should().Equal(("RECOMENDA_APROVACAO", Kevin.Nome), ("RECOMENDA_AJUSTE", Lucia.Nome));
        detalhe.GetProperty("aprovacao").GetProperty("manifestacaoDesfavoravel").GetBoolean().Should().BeTrue();
    }

    [Fact(DisplayName = "Editar o item solicitado sem reiniciar mantém o ciclo e as manifestações vigentes")]
    public async Task EdicaoSemReinicio_MantemAsVigentes()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, "DADO_DO_CANDIDATO");
        (await ManifestarAsync(client, Kevin, "DADO_DO_CANDIDATO", id, "RECOMENDA_NAO_USO")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await EditarDadoAsync(client, id)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        JsonElement detalhe = await DetalheAsync(client, "DADO_DO_CANDIDATO", id);
        (detalhe.GetProperty("aprovacao").GetProperty("ciclo").GetInt32(), detalhe.GetProperty("manifestacoesVigentes").GetArrayLength()).Should().Be((1, 1));
    }

    [Theory(DisplayName = "Editar o item devolvido ou com ajuste recomendado reinicia o ciclo e encerra as manifestações dele")]
    [InlineData("DEVOLUCAO", null)]
    [InlineData("AJUSTE_RECOMENDADO", "SENSIVEL")]
    public async Task EdicaoComReinicio_EncerraOCiclo(string decisao, string? recomendada)
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, "DADO_DO_CANDIDATO");
        (await ManifestarAsync(client, Kevin, "DADO_DO_CANDIDATO", id, "RECOMENDA_NAO_USO")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await DecidirComoAsync(client, Betina, "DADO_DO_CANDIDATO", id, decisao, "O dado é sensível.", recomendada)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await EditarDadoAsync(client, id)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        JsonElement detalhe = await DetalheAsync(client, "DADO_DO_CANDIDATO", id);
        (detalhe.GetProperty("aprovacao").GetProperty("ciclo").GetInt32(), detalhe.GetProperty("manifestacoesVigentes").GetArrayLength()).Should().Be((2, 0));
        (await HistoricoAsync(client, Kevin, "DADO_DO_CANDIDATO", id)).Should().ContainSingle().Which.GetProperty("situacao").GetString().Should().Be("ENCERRADA");
    }

    private static Task<HttpResponseMessage> EditarDadoAsync(HttpClient client, Guid id) =>
        Enviar(client, HttpMethod.Put, $"{Dados}/{id}", Isabella, new { nome = $"{Marca()} Renda familiar", descricao = "Renda bruta declarada pelo candidato." });
}
