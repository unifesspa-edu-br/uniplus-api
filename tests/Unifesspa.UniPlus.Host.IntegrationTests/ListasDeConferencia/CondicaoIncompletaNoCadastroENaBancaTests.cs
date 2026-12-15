namespace Unifesspa.UniPlus.Host.IntegrationTests.ListasDeConferencia;

using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoHostCollection.Name)]
public sealed class CondicaoIncompletaNoCadastroENaBancaTests(MonolitoPostgresFixture fixture) : IAsyncLifetime
{
    private const string Conta = "teste.condicao.incompleta.banca";
    private const string Admin = "/api/configuracao/admin/listas-de-conferencia";
    private Guid _processo;

    public static TheoryData<string, string, string> Casos => new()
    {
        { "dado ausente", """{"operador":"IGUAL","valor":true}""", "dado" },
        { "valor ausente", """{"dado":"QUILOMBOLA","operador":"IGUAL"}""", "valor" },
        { "valor nulo", """{"dado":"QUILOMBOLA","operador":"IGUAL","valor":null}""", "valor" },
        { "dado em branco", """{"dado":" ","operador":"IGUAL","valor":true}""", "dado" },
        { "operador ausente", """{"dado":"QUILOMBOLA","valor":true}""", "operador" }
    };

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);

    public async Task DisposeAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM selecao.processos_seletivos WHERE id = {_processo}");
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    }

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task Gravar_MesmaCondicaoIncompleta_RecusaIgualmente(string caso, string condicao, string campo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (Guid processo, JsonArray fases) = await PreparoDaBancaComLista.PrepararAsync(fixture, cliente, Conta, id => _processo = id);
        JsonObject item = CriarItem(condicao);
        JsonObject lista = new() { ["codigo"] = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), ["nome"] = "Lista fictícia", ["itens"] = new JsonArray(item.DeepClone()) };
        PreparoDaBancaComLista.Banca(fases)["itensDeConferencia"] = new JsonArray(item.DeepClone());
        using HttpResponseMessage cadastro = await PreparoDaBancaComLista.EnviarAsync(cliente, HttpMethod.Post, Admin, lista, Conta);
        using HttpResponseMessage banca = await PreparoDaBancaComLista.EnviarAsync(cliente, HttpMethod.Put, $"/api/selecao/processos-seletivos/{processo}/cronograma-fases", fases, Conta);
        await ConferirRecusasAsync(cadastro, banca, campo, caso);
    }

    private static JsonObject CriarItem(string condicao) => new()
    {
        ["chave"] = "documento",
        ["texto"] = "Conferir documento",
        ["condicoes"] = new JsonArray(new JsonArray(JsonNode.Parse(condicao)))
    };

    private static async Task ConferirRecusasAsync(HttpResponseMessage cadastro, HttpResponseMessage banca, string campo, string caso)
    {
        JsonNode primeira = (await cadastro.Content.ReadFromJsonAsync<JsonNode>())!;
        JsonNode segunda = (await banca.Content.ReadFromJsonAsync<JsonNode>())!;
        cadastro.IsSuccessStatusCode.Should().BeFalse(caso);
        banca.StatusCode.Should().Be(cadastro.StatusCode, caso);
        segunda["code"]!.GetValue<string>().Should().Be(primeira["code"]!.GetValue<string>(), caso);
        string sufixo = $".condicoes[0][0].{campo}";
        JsonNode erroCadastro = ErroNoCampo(primeira, sufixo);
        JsonNode erroBanca = ErroNoCampo(segunda, sufixo);
        erroBanca["code"]!.GetValue<string>().Should().Be(erroCadastro["code"]!.GetValue<string>(), caso);
    }

    private static JsonNode ErroNoCampo(JsonNode problema, string sufixo) =>
        problema["errors"]!.AsArray().Single(erro => erro!["field"]!.GetValue<string>().EndsWith(sufixo, StringComparison.Ordinal))!;
}
