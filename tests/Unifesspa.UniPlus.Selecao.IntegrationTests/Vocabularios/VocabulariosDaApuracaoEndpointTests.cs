namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Vocabularios;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class VocabulariosDaApuracaoEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("sugestoes-apuracao", "sugestao-apuracao", new[] { "DEFERIR", "NAO_DEFERIR", "SEM_SUGESTAO" })]
    [InlineData("situacoes-parecer-apuracao", "situacao-parecer-apuracao", new[] { "SEM_PARECER", "COM_PARECER" })]
    public async Task Listar_SemAutenticacao_DevolveCodigosERotulos(string rota, string recurso, string[] codigos)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/selecao/vocabularios/{rota}", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be($"application/vnd.uniplus.{recurso}.v1+json");
        Opcao[]? opcoes = await response.Content.ReadFromJsonAsync<Opcao[]>();
        opcoes.Should().NotBeNull();
        opcoes!.Select(static opcao => opcao.Codigo).Should().Equal(codigos);
        opcoes.Should().AllSatisfy(static opcao => opcao.Rotulo.Should().NotBeNullOrWhiteSpace());
    }

    [Theory]
    [InlineData("sugestoes-apuracao", "sugestao-apuracao")]
    [InlineData("situacoes-parecer-apuracao", "situacao-parecer-apuracao")]
    public async Task Listar_VersaoDesconhecida_Recusa(string rota, string recurso)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri($"/api/selecao/vocabularios/{rota}", UriKind.Relative));
        request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse($"application/vnd.uniplus.{recurso}.v9+json"));

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    private sealed record Opcao(string Codigo, string Rotulo);
}
