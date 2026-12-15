namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ListaDeConferenciaAdminEndpointTests(ConfiguracaoEndpointFixture fixture) : IAsyncLifetime
{
    private const string Base = "/api/configuracao/admin/listas-de-conferencia";
    private const string Pessoa = "teste.lista.consulta";
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);

    [Fact]
    public async Task Cadastro_CicloIntegral_PreservaCondicoes()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        string codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant();
        using HttpResponseMessage criada = await EnviarAsync(client, HttpMethod.Post, Base, Corpo(codigo), true);
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid id = await criada.Content.ReadFromJsonAsync<Guid>();
        await ConferirLeituraAsync(client, id, "Texto", true);
        using HttpResponseMessage atualizada = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}", Corpo(codigo, "Texto alterado"), true);
        atualizada.StatusCode.Should().Be(HttpStatusCode.NoContent, await atualizada.Content.ReadAsStringAsync());
        await ConferirLeituraAsync(client, id, "Texto alterado", true);
        await AlternarSituacaoAsync(client, id);
    }

    [Fact]
    public async Task Escrita_PermissaoSomenteConsulta_Recusa()
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoConfiguracao.ListasDeConferenciaConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Pessoa, perfil, EscopoDaConcessao.DaInstituicao());
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{Guid.NewGuid()}", Corpo("LISTA"), false);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Leitura_SemPermissao_RecusaAntesDeConsultar()
    {
        IListaDeConferenciaRepository repositorio = Substitute.For<IListaDeConferenciaRepository>();
        using WebApplicationFactory<HostAssemblyMarker> fabrica = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(repositorio))));
        using HttpClient client = fabrica.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Get, $"{Base}/{Guid.NewGuid()}", null, false);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await repositorio.DidNotReceiveWithAnyArgs().ObterPorIdParaLeituraAsync(default, default);
    }


    [Fact]
    public async Task Criar_RecusasAcumuladas_MantemOrdemECodigoPorUltimo()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        string codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant();
        using HttpResponseMessage primeira = await EnviarAsync(client, HttpMethod.Post, Base, Corpo(codigo), true);
        primeira.StatusCode.Should().Be(HttpStatusCode.Created);
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, CorpoInvalido(codigo), true);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string corpo = await resposta.Content.ReadAsStringAsync();
        corpo.Should().NotContain("FICTICIO_DESCONHECIDO");
        using JsonDocument json = JsonDocument.Parse(corpo);
        string[] campos = [.. json.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()!)];
        campos.Should().Equal("itens[0].condicoes[0]", "itens[1].chave", "itens[1].condicoes[0][0].codigoDoDado", "codigo");
    }

    private static object CorpoInvalido(string codigo) => new
    {
        codigo,
        nome = "Lista",
        itens = new object[] {
            new { chave = "a", texto = "A", condicoes = new object[] { Array.Empty<object>() } },
            new { chave = "a", texto = "B", condicoes = new[] { new[] { new { codigoDoDado = "FICTICIO_DESCONHECIDO", operador = "IGUAL", valor = true } } } } }
    };

    private static async Task ConferirLeituraAsync(HttpClient client, Guid id, string texto, bool ativo)
    {
        using HttpResponseMessage leitura = await EnviarAsync(client, HttpMethod.Get, $"{Base}/{id}", null, true);
        leitura.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("ativo").GetBoolean().Should().Be(ativo);
        json.RootElement.GetProperty("itens")[0].GetProperty("texto").GetString().Should().Be(texto);
        json.RootElement.GetProperty("itens")[0].GetProperty("condicoes")[0][0].GetProperty("codigoDoDado").GetString().Should().Be("QUILOMBOLA");
    }

    private static async Task AlternarSituacaoAsync(HttpClient client, Guid id)
    {
        using HttpResponseMessage desativada = await EnviarAsync(client, HttpMethod.Delete, $"{Base}/{id}", null, true);
        desativada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirLeituraAsync(client, id, "Texto alterado", false);
        using HttpResponseMessage ativada = await EnviarAsync(client, HttpMethod.Post, $"{Base}/{id}/ativacao", null, true);
        ativada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirLeituraAsync(client, id, "Texto alterado", true);
    }

    private static object Corpo(string codigo, string texto = "Texto") => new
    {
        codigo,
        nome = "Lista",
        itens = new[] {
        new { chave = "a", texto, condicoes = new[] { new[] { new { codigoDoDado = "QUILOMBOLA", operador = "IGUAL", valor = true } } } } }
    };
    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, HttpMethod metodo, string url, object? corpo, bool admin)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(url, UriKind.Relative));
        pedido.Headers.TryAddWithoutValidation("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.TryAddWithoutValidation(admin ? TestAuthHandler.RolesHeader : TestAuthHandler.UserIdHeader, admin ? "plataforma-admin" : Pessoa);
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await client.SendAsync(pedido);
    }
}
