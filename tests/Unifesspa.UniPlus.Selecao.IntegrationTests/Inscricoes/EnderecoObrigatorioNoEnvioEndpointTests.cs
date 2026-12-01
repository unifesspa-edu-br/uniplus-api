namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class EnderecoObrigatorioNoEnvioEndpointTests(InstantesEmResiduoFixture fixture)
{
    private const string Campo = "ENDERECO_RESIDENCIAL";
    private const string Bairro = "uniplus.selecao.inscricao.endereco_bairro_obrigatorio";
    private const string Logradouro = "uniplus.selecao.inscricao.endereco_logradouro_obrigatorio";

    [Theory]
    [InlineData(null, "Bairro Modelo", Logradouro)]
    [InlineData("  ", "Bairro Modelo", Logradouro)]
    [InlineData("Rua Exemplo", null, Bairro)]
    [InlineData("Rua Exemplo", "  ", Bairro)]
    public async Task Enviar_ComComponenteAusente_RecusaNoEndereco(string? logradouro, string? bairro, string codigo)
    {
        using HttpResponseMessage resposta = await EnviarEnderecoAsync(logradouro, bairro);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Recusas(corpo).Should().Contain(e => CampoDoErro(e) == Campo + (codigo == Logradouro ? ".logradouro" : ".bairro") && e.GetProperty("code").GetString() == codigo);
        corpo.RootElement.ToString().Should().NotContain("Complemento fictício");
    }

    [Fact]
    public async Task Enviar_ComDoisComponentesAusentes_AcumulaAsDuasRecusas()
    {
        using HttpResponseMessage resposta = await EnviarEnderecoAsync(null, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Recusas(corpo).Should().Contain(e => CampoDoErro(e) == Campo + ".logradouro" && e.GetProperty("code").GetString() == Logradouro);
        Recusas(corpo).Should().Contain(e => CampoDoErro(e) == Campo + ".bairro" && e.GetProperty("code").GetString() == Bairro);
    }

    private static string? CampoDoErro(JsonElement erro) => erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null;

    private static JsonElement.ArrayEnumerator Recusas(JsonDocument corpo) => corpo.RootElement.GetProperty("errors").EnumerateArray();

    private async Task<HttpResponseMessage> EnviarEnderecoAsync(string? logradouro, string? bairro)
    {
        (Guid processoId, _) = await ProcessoPublicadoComExigenciaDeDocumento.PublicarAsync(fixture.Factory);
        string rota = $"/api/selecao/processos-seletivos/{processoId}/inscricao";
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage inicio = Pedido(HttpMethod.Post, rota, "inscricao");
        using HttpResponseMessage rascunho = await client.SendAsync(inicio);
        rascunho.StatusCode.Should().Be(HttpStatusCode.OK, await rascunho.Content.ReadAsStringAsync());
        string etag = await LerEtagAsync(client, rota);
        using HttpRequestMessage envio = Pedido(HttpMethod.Post, rota + "/envio", "recibo-da-inscricao");
        envio.Headers.TryAddWithoutValidation("If-Match", etag);
        envio.Content = Corpo(logradouro, bairro);
        return await client.SendAsync(envio);
    }

    private static async Task<string> LerEtagAsync(HttpClient client, string rota)
    {
        using HttpRequestMessage leitura = Pedido(HttpMethod.Get, rota, "inscricao");
        using HttpResponseMessage atual = await client.SendAsync(leitura);
        atual.StatusCode.Should().Be(HttpStatusCode.OK);
        return atual.Headers.ETag!.Tag;
    }

    private static StringContent Corpo(string? logradouro, string? bairro) => new(JsonSerializer.Serialize(new
    {
        respostas = new Dictionary<string, object> { [Campo] = new { cep = "99999-000", logradouro, bairro, complemento = "Complemento fictício" } },
    }), Encoding.UTF8, "application/json");

    private static HttpRequestMessage Pedido(HttpMethod metodo, string rota, string recurso)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "candidata-endereco-teste");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", $"application/vnd.uniplus.{recurso}.v1+json");
        return pedido;
    }
}
