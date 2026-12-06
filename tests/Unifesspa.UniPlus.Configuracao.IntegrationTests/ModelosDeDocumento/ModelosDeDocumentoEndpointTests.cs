namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModelosDeDocumentoEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Conta = "modelo.documento.teste";
    private const string Rota = "/api/configuracao/admin/modelos-documento";

    [Fact]
    public async Task Cadastrar_SemPermissaoECorpoInvalido_RecusaAntesDeLerCorpo()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarRequisicao(HttpMethod.Post, Rota);
        request.Content = new StringContent("{", Encoding.UTF8, "application/json");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Listar_VersaoDesconhecidaDaMidiaDoRecurso_Retorna406()
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.ModelosDocumentoManter.Codigo);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarRequisicao(HttpMethod.Get, Rota);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.modelo-documento.v9+json"));
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    [Fact]
    public async Task IniciarEnvio_SemPermissaoECorpoInvalido_RecusaAntesDeLerCorpo()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarRequisicao(HttpMethod.Post, $"{Rota}/{Guid.NewGuid()}/arquivos");
        request.Content = new StringContent("{", Encoding.UTF8, "application/json");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static HttpRequestMessage CriarRequisicao(HttpMethod metodo, string rota)
    {
        HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.Add(TestAuthHandler.UserIdHeader, Conta);
        return request;
    }
}
