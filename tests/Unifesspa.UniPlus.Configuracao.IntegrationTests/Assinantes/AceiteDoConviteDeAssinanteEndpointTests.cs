namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes.ChamadasDeAssinantes;

/// <summary>
/// A pessoa autenticada abre o convite pela referência no corpo, sem permissão do catálogo. Referência desconhecida,
/// ausente, CPF da conta inválido ou diferente e conta diferente recebem a mesma resposta, sem guardar em cache e sem dado
/// pessoal. A consulta nunca é um GET com a referência na rota.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AceiteDoConviteDeAssinanteEndpointTests
{
    private const string Desconhecida = "referência desconhecida";
    private const string Rota = "/api/configuracao/convites-de-assinante";
    private const string CpfInvalido = "11111111111";
    private const string CpfDeOutraPessoa = "29537995593";
    private const string Prefixo = "uniplus.configuracao.cadastro_de_assinantes.";

    private readonly ConfiguracaoEndpointFixture _fixture;

    public AceiteDoConviteDeAssinanteEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    public static TheoryData<string> Causas => [Desconhecida, "referência ausente", "CPF inválido", "CPF de outra pessoa", "conta de outra pessoa"];

    [Theory(DisplayName = "A consulta do convite recusa cada causa com a mesma resposta, sem guardar em cache")]
    [MemberData(nameof(Causas))]
    public async Task Consulta_CadaCausa_MesmaRespostaSemCache(string causa)
    {
        using HttpResponseMessage referencia = await EnviarAsync("/consulta", Corpo(Desconhecida), null, Desconhecida);
        using HttpResponseMessage resposta = await EnviarAsync("/consulta", Corpo(causa), null, causa);

        await ConferirRecusaIndistinguivelAsync(resposta, referencia);
    }

    [Theory(DisplayName = "O aceite recusa cada causa com a mesma resposta, sem guardar em cache")]
    [MemberData(nameof(Causas))]
    public async Task Aceite_CadaCausa_MesmaRespostaSemCache(string causa)
    {
        using HttpResponseMessage referencia = await EnviarAsync("/aceite", Corpo(Desconhecida), RevisaoValida, Desconhecida);
        using HttpResponseMessage resposta = await EnviarAsync("/aceite", Corpo(causa), RevisaoValida, causa);

        await ConferirRecusaIndistinguivelAsync(resposta, referencia);
    }

    [Fact(DisplayName = "O aceite sem If-Match responde 428, qualquer que seja a referência")]
    public async Task Aceite_SemIfMatch_428()
    {
        using HttpResponseMessage resposta = await EnviarAsync("/aceite", Corpo(Desconhecida), null, Desconhecida);

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
        (await ProblemaAsync(resposta)).GetProperty("code").GetString().Should().Be(Prefixo + "precondicao_requerida");
    }

    [Theory(DisplayName = "O aceite com If-Match fora do formato responde 400")]
    [InlineData("W/\"1\"")]
    [InlineData("*")]
    [InlineData("1")]
    public async Task Aceite_IfMatchMalformado_400(string ifMatch)
    {
        using HttpResponseMessage resposta = await EnviarAsync("/aceite", Corpo(Desconhecida), ifMatch, Desconhecida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemaAsync(resposta)).GetProperty("code").GetString().Should().Be(Prefixo + "precondicao_malformada");
    }

    [Fact(DisplayName = "A recusa não traz a referência nem o CPF informados")]
    public async Task Recusa_NaoTrazDadoInformado()
    {
        Guid referencia = Guid.NewGuid();

        using HttpResponseMessage resposta = await EnviarAsync("/consulta", new { referencia }, null, "CPF de outra pessoa");

        string texto = await resposta.Content.ReadAsStringAsync();
        texto.Should().NotContain(referencia.ToString()).And.NotContain(CpfDeOutraPessoa);
    }

    [Fact(DisplayName = "A consulta não existe como GET com a referência na rota")]
    public async Task Consulta_Get_405()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Autenticada(new(HttpMethod.Get, new Uri($"{Rota}/consulta/{Guid.NewGuid()}", UriKind.Relative)), null, Desconhecida);

        using HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
    }

    [Theory(DisplayName = "Sem autenticação, a consulta e o aceite respondem 401")]
    [InlineData("/consulta")]
    [InlineData("/aceite")]
    public async Task SemAutenticacao_401(string sufixo)
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await client.PostAsJsonAsync(new Uri(Rota + sufixo, UriKind.Relative), new { referencia = Guid.NewGuid() });

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static async Task ConferirRecusaIndistinguivelAsync(HttpResponseMessage resposta, HttpResponseMessage referencia)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        JsonElement problema = await ProblemaAsync(resposta);
        problema.GetProperty("code").GetString().Should().Be(CodigoConviteIndisponivel);
        Identidade(problema).Should().Be(Identidade(await ProblemaAsync(referencia)));
        resposta.Headers.CacheControl.Should().NotBeNull();
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Headers.ETag.Should().BeNull();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be(referencia.Content.Headers.ContentType!.MediaType);
    }

    private static object Corpo(string causa) => causa == "referência ausente" ? new { } : new { referencia = Guid.NewGuid() };

    private async Task<HttpResponseMessage> EnviarAsync(string sufixo, object corpo, string? ifMatch, string causa)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Autenticada(new(HttpMethod.Post, new Uri(Rota + sufixo, UriKind.Relative)) { Content = JsonContent.Create(corpo) }, ifMatch, causa);
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage Autenticada(HttpRequestMessage request, string? ifMatch, string causa)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, causa == "conta de outra pessoa" ? "conta.diferente" : "conta.convidada");
        request.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, causa switch
        {
            "CPF inválido" => CpfInvalido,
            "CPF de outra pessoa" => CpfDeOutraPessoa,
            _ => TestAuthHandler.CpfPadrao,
        });
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return request;
    }
}
