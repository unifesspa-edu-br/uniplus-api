namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AtualizacaoDeModalidadeInexistenteEndpointTests
{
    private const string Raiz = "/api/configuracao/admin/modalidades";
    private readonly ConfiguracaoEndpointFixture _fixture;

    public AtualizacaoDeModalidadeInexistenteEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "PUT de modalidade inexistente com JSON malformado retorna 400 de leitura")]
    public async Task Atualizar_IdInexistenteEJsonMalformado_Retorna400SemErrosDeCampo()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Put, new Uri($"{Raiz}/{Guid.NewGuid()}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = new StringContent("{\"id\":", Encoding.UTF8, "application/json");

        using HttpResponseMessage resposta = await client.SendAsync(pedido);

        await ConferirAsync(resposta, "uniplus.requisicao.malformada");
    }

    [Fact(DisplayName = "PUT de modalidade inexistente com IDs divergentes retorna 400 da fronteira")]
    public async Task Atualizar_IdInexistenteEIdDoCorpoDiferente_Retorna400SemErrosDeCampo()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid idDaRota = Guid.NewGuid();

        using HttpResponseMessage resposta = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{idDaRota}", new { id = Guid.NewGuid(), nome = "Modalidade de teste" });

        await ConferirAsync(resposta, "uniplus.contract.id_path_body_divergente");
    }

    [Fact(DisplayName = "PUT de modalidade inexistente soma as recusas e o aviso")]
    public async Task Atualizar_IdInexistenteECamposInvalidos_RetornaRecusasEInexistencia()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = Guid.NewGuid();
        using HttpResponseMessage resposta = await ModalidadeRecusasJuntasEndpointTests.EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", new { id, nome = new string('n', 201), descricao = new string('d', 301), baseLegal = new string('b', 501), remanejamento = new { destino = "AC" } });
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.modalidade.nome_tamanho");
        JsonElement[] erros = doc.RootElement.GetProperty("errors").EnumerateArray().ToArray();
        erros.Select(e => (e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, e.GetProperty("code").GetString()))
            .Should().Equal(("nome", "uniplus.configuracao.modalidade.nome_tamanho"),
                ("descricao", "uniplus.configuracao.modalidade.descricao_tamanho"),
                ("baseLegal", "uniplus.configuracao.modalidade.base_legal_tamanho"),
                (null, "uniplus.configuracao.modalidade.estrutura_protegida_nao_editavel"),
                (null, "uniplus.configuracao.modalidade.nao_encontrada"));
    }

    private static async Task ConferirAsync(HttpResponseMessage resposta, string codigo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be(codigo);
        doc.RootElement.TryGetProperty("errors", out _).Should().BeFalse();
    }
}
