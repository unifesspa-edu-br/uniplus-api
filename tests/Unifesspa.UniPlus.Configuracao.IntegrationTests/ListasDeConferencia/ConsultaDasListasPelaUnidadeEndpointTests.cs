namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ConsultaDasListasPelaUnidadeEndpointTests(ConfiguracaoEndpointFixture fixture) : IAsyncLifetime
{
    private const string Pessoa = "teste.listas";
    private const string Base = "/api/configuracao/admin/listas-de-conferencia";
    private readonly ConfiguracaoEndpointFixture _fixture = fixture;
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Pessoa);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Pessoa);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consulta_ComConcessaoNaUnidade_Passa(bool detalhe)
    {
        Guid id = await CriarAsync();
        await ConcederAsync(PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade.Codigo);
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Get, detalhe ? $"{Base}/{id}" : Base);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Consulta_SemPermissaoAdequada_RecusaAntesDaLeitura(bool detalhe, bool outraPermissao)
    {
        if (outraPermissao) await ConcederAsync("selecao:processos:acompanhar");
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Get, detalhe ? $"{Base}/{Guid.NewGuid()}" : Base);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("ATIVAR")]
    [InlineData("DELETE")]
    public async Task Alteracao_ComConsultaNaUnidade_ExigeManter(string operacao)
    {
        await ConcederAsync(PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade.Codigo);
        Guid id = Guid.NewGuid();
        HttpMethod metodo = operacao switch { "PUT" => HttpMethod.Put, "DELETE" => HttpMethod.Delete, _ => HttpMethod.Post };
        string url = operacao switch { "POST" => Base, "ATIVAR" => $"{Base}/{id}/ativacao", _ => $"{Base}/{id}" };
        using HttpResponseMessage resposta = await EnviarAsync(metodo, url, new { codigo = "LISTA_TESTE", nome = "Lista", itens = Array.Empty<object>() });
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<Guid> CriarAsync()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(Base, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), nome = "Lista", itens = Array.Empty<object>() });
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task ConcederAsync(string permissao)
    {
        IServiceProvider servicos = _fixture.Factory.Services;
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, permissao);
        await ConcessoesDeTeste.ConcederAsync(servicos, Pessoa, perfil, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string url, object? corpo = null)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(url, UriKind.Relative));
        pedido.Content = corpo is null ? null : JsonContent.Create(corpo);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Pessoa);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(pedido);
    }
}
