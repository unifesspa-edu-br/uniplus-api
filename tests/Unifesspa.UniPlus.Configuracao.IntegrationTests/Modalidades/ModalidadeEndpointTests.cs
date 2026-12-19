namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Regras.Enums;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModalidadeEndpointTests
{
    private const string Raiz = "/api/configuracao/admin/modalidades";
    private readonly ConfiguracaoEndpointFixture _fixture;

    public ModalidadeEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "GET de modalidades retorna o tipo de conteúdo esperado")]
    public async Task Listar_Retorna200ComVendorMime()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/configuracao/modalidades", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/vnd.uniplus.modalidade.v1+json");
    }

    [Fact(DisplayName = "GET de modalidade inexistente retorna 404")]
    public async Task ObterPorId_NaoExiste_Retorna404()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/configuracao/modalidades/{Guid.NewGuid()}", UriKind.Relative));
        await RespostaDeNaoEncontrado.ConferirAsync(response, "uniplus.configuracao.modalidade.nao_encontrada");
    }

    [Fact(DisplayName = "GET de modalidade entregue pelo sistema retorna estrutura e links")]
    public async Task Obter_ModalidadeEntregue_RetornaCamposELinks()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonElement root = await LerModalidade(client, IdSemeado("LB_PPI"));
        root.GetProperty("codigo").GetString().Should().Be("LB_PPI");
        root.GetProperty("naturezaLegal").GetProperty("codigo").GetString().Should().Be("COTA_RESERVADA");
        root.GetProperty("composicaoVagas").GetProperty("codigo").GetString().Should().Be("DENTRO_DA_RESERVA_LEGAL");
        root.GetProperty("remanejamento").GetProperty("regra").GetProperty("codigo").GetString().Should().Be("SEGUE_ORDEM_DE_REMANEJAMENTO");
        JsonElement condicao = CondicaoDeOpcaoPelasCotas(root);
        condicao.GetProperty("dado").GetString().Should().Be("OPTOU_PELAS_COTAS_DA_LEI");
        condicao.GetProperty("operador").GetProperty("codigo").GetString().Should().Be("IGUAL");
        condicao.GetProperty("operador").GetProperty("rotulo").GetString()
            .Should().Be(OperadoresDoDado.Rotulo(Operador.Igual, QuantidadeDeValores.ValorUnico));
        condicao.GetProperty("valor").GetBoolean().Should().BeTrue();
        root.GetProperty("legalFixa").GetBoolean().Should().BeTrue();
        root.TryGetProperty("_links", out _).Should().BeTrue();
    }

    [Fact(DisplayName = "PUT corrige nome, descrição e base legal de AC_PCD")]
    public async Task Atualizar_NomeNovo_Retorna204EPersiste()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        await using ModalidadeRestauravel modalidade = await ModalidadeRestauravel.AbrirAsync(client, IdSemeado("AC_PCD"));
        string nome = $"Modalidade de teste {Guid.NewGuid():N}";
        using HttpResponseMessage response = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{modalidade.Id}",
            new { id = modalidade.Id, nome, descricao = "Descrição de teste", baseLegal = "Base legal de teste" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        JsonElement root = await LerModalidade(client, modalidade.Id);
        root.GetProperty("nome").GetString().Should().Be(nome);
        root.GetProperty("descricao").GetString().Should().Be("Descrição de teste");
        root.GetProperty("baseLegal").GetString().Should().Be("Base legal de teste");
    }

    [Fact(DisplayName = "PUT com remanejamento recusa e preserva a modalidade")]
    public async Task Atualizar_ComRemanejamento_Retorna422ENaoGrava()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = IdSemeado("AC_PCD");
        JsonElement antes = await LerModalidade(client, id);
        using HttpResponseMessage response = await EnviarComRemanejamentoAsync(client, id);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument erro = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        erro.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.modalidade.estrutura_protegida_nao_editavel");
        erro.RootElement.TryGetProperty("errors", out _).Should().BeFalse();
        erro.RootElement.TryGetProperty("field", out _).Should().BeFalse();
        erro.RootElement.GetProperty("detail").GetString().Should().Be("O pedido traz campo além de nome, descrição e base legal. Só esses três campos mudam pelo cadastro; natureza, composição das vagas, remanejamento, regra de aplicabilidade e ação no indeferimento são entregues pelo sistema.");
        (await LerModalidade(client, id)).GetRawText().Should().Be(antes.GetRawText());
    }

    [Fact(DisplayName = "PUT sem nome retorna a recusa de nome obrigatório")]
    public async Task Atualizar_SemNome_Retorna422()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = IdSemeado("AC_I");
        using HttpResponseMessage response = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", new { id, nome = (string?)null, descricao = (string?)null, baseLegal = (string?)null });
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument erro = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        erro.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.modalidade.nome_obrigatorio");
    }

    [Fact(DisplayName = "PUT aceita o próprio nome da modalidade")]
    public async Task Atualizar_ProprioNome_Retorna204()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = IdSemeado("AC_I");
        JsonElement antes = await LerModalidade(client, id);
        try
        {
            using HttpResponseMessage response = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
                client, HttpMethod.Put, $"{Raiz}/{id}", new { id, nome = antes.GetProperty("nome").GetString(), descricao = "Descrição nova", baseLegal = (string?)null });
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await LerModalidade(client, id)).GetProperty("nome").GetString().Should().Be(antes.GetProperty("nome").GetString());
        }
        finally
        {
            await RestaurarAsync(client, id, antes);
        }
    }

    [Theory(DisplayName = "POST e DELETE de modalidades não existem")]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task EscritaRetirada_Retorna404Ou405(string metodo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        string rota = metodo == "POST" ? Raiz : $"{Raiz}/{IdSemeado("AC")}";
        using HttpResponseMessage response = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(client, new HttpMethod(metodo), rota, new { });
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
    }

    private static Task<HttpResponseMessage> EnviarComRemanejamentoAsync(HttpClient client, Guid id) =>
        ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", new { id, nome = $"Teste {Guid.NewGuid():N}", descricao = "Teste", baseLegal = "Teste", remanejamento = new { destino = "AC" } });

    private static JsonElement CondicaoDeOpcaoPelasCotas(JsonElement modalidade) =>
        modalidade.GetProperty("regraDeAplicabilidade").EnumerateArray()
            .SelectMany(static clausula => clausula.EnumerateArray())
            .First(static item => item.GetProperty("dado").GetString() == "OPTOU_PELAS_COTAS_DA_LEI");

    private sealed class ModalidadeRestauravel(HttpClient client, Guid id, JsonElement antes) : IAsyncDisposable
    {
        public Guid Id { get; } = id;

        public static async Task<ModalidadeRestauravel> AbrirAsync(HttpClient client, Guid id) =>
            new(client, id, await LerModalidade(client, id));

        public async ValueTask DisposeAsync() => await RestaurarAsync(client, Id, antes);
    }

    internal static async Task RestaurarAsync(HttpClient client, Guid id, JsonElement antes)
    {
        using HttpResponseMessage resposta = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", new
            {
                id,
                nome = antes.GetProperty("nome").GetString(),
                descricao = antes.GetProperty("descricao").GetString(),
                baseLegal = antes.GetProperty("baseLegal").GetString(),
            });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    internal static Guid IdSemeado(string codigo) => ModalidadeSeed.Itens.Single(i => i.Codigo == codigo).Id;

    internal static async Task<JsonElement> LerModalidade(HttpClient client, Guid id)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/configuracao/modalidades/{id}", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }
}
