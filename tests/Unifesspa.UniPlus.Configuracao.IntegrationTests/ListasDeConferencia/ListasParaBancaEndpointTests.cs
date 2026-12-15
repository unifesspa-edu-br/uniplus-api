namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ListasParaBancaEndpointTests(ConfiguracaoEndpointFixture fixture) : IAsyncLifetime
{
    private const string Pessoa = "teste.banca.listas";
    private const string Admin = "/api/configuracao/admin/listas-de-conferencia";
    private readonly IAcessoParaConfigurarOProcesso _acesso = Substitute.For<IAcessoParaConfigurarOProcesso>();
    private readonly Guid _processo = Guid.NewGuid();
    private string Rota => $"/api/configuracao/admin/processos-seletivos/{_processo}/listas-de-conferencia-para-banca";
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Consulta_SemConcessao_RecusaAntesDaPorta(bool detalhe, bool administrador)
    {
        using WebApplicationFactory<HostAssemblyMarker> fabrica = CriarFactory();
        using HttpResponseMessage resposta = await EnviarAsync(fabrica, detalhe ? $"{Rota}/{Guid.NewGuid()}" : Rota, administrador);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await _acesso.DidNotReceiveWithAnyArgs().ExigirAsync(Arg.Any<IVerificadorDeAcesso>(), default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consulta_ComPermissaoEProcessoNegado_DevolveProcessoNaoEncontrado(bool detalhe)
    {
        await ConcederAsync(PermissaoConfiguracao.ListasDeConferenciaConsultar, false);
        _acesso.ExigirAsync(Arg.Any<IVerificadorDeAcesso>(), _processo, Arg.Any<CancellationToken>()).Returns(ResultadoDoAcesso.Negado);
        using WebApplicationFactory<HostAssemblyMarker> fabrica = CriarFactory();
        using HttpResponseMessage resposta = await EnviarAsync(fabrica, detalhe ? $"{Rota}/{Guid.NewGuid()}" : Rota);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("processo_nao_encontrado");
    }

    [Fact]
    public async Task Consulta_ComPermissaoNaUnidade_ExibeSomenteAtivasEAdminAindaExibeInativa()
    {
        Guid ativa = await CriarAsync();
        Guid inativa = await CriarAsync();
        await DesativarAsync(inativa);
        await ConcederAsync(PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade, true);
        _acesso.ExigirAsync(Arg.Any<IVerificadorDeAcesso>(), _processo, Arg.Any<CancellationToken>()).Returns(ResultadoDoAcesso.Permitido);
        using WebApplicationFactory<HostAssemblyMarker> fabrica = CriarFactory();
        await ConferirListagemAsync(fabrica, ativa, inativa);
        await ConferirDetalhesAsync(fabrica, ativa, inativa);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarFactory() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(_acesso))));

    private async Task ConferirListagemAsync(WebApplicationFactory<HostAssemblyMarker> fabrica, Guid ativa, Guid inativa)
    {
        using HttpResponseMessage resposta = await EnviarAsync(fabrica, Rota);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        string corpo = await resposta.Content.ReadAsStringAsync();
        corpo.Should().Contain(ativa.ToString()).And.NotContain(inativa.ToString());
        using HttpResponseMessage admin = await EnviarAsync(fabrica, Admin);
        (await admin.Content.ReadAsStringAsync()).Should().Contain(inativa.ToString());
    }

    private async Task ConferirDetalhesAsync(WebApplicationFactory<HostAssemblyMarker> fabrica, Guid ativa, Guid inativa)
    {
        using HttpResponseMessage presente = await EnviarAsync(fabrica, $"{Rota}/{ativa}");
        using HttpResponseMessage ausente = await EnviarAsync(fabrica, $"{Rota}/{inativa}");
        using HttpResponseMessage admin = await EnviarAsync(fabrica, $"{Admin}/{inativa}");
        presente.StatusCode.Should().Be(HttpStatusCode.OK);
        ausente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ausente.Content.ReadAsStringAsync()).Should().Contain("nao_encontrada");
        admin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task ConcederAsync(PermissaoConfiguracao permissao, bool unidade)
    {
        IServiceProvider servicos = fixture.Factory.Services;
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, permissao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, Pessoa, perfil, unidade ? EscopoDaConcessao.DaUnidade(Guid.NewGuid()) : EscopoDaConcessao.DaInstituicao());
    }

    private static async Task<HttpResponseMessage> EnviarAsync(WebApplicationFactory<HostAssemblyMarker> fabrica, string url, bool administrador = false)
    {
        using HttpClient cliente = fabrica.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(url, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Pessoa);
        if (administrador) pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return await cliente.SendAsync(pedido);
    }

    private async Task<Guid> CriarAsync()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(Admin, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), nome = "Lista", itens = Array.Empty<object>() });
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task DesativarAsync(Guid id)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"{Admin}/{id}", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.EnsureSuccessStatusCode();
    }
}
