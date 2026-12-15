namespace Unifesspa.UniPlus.Host.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

[Collection(MonolitoHostCollection.Name)]
public sealed class CopiaDaListaNaBancaDoRascunhoTests(MonolitoPostgresFixture fixture) : IAsyncLifetime
{
    private const string Conta = "teste.copia.lista.banca";
    private const string Admin = "/api/configuracao/admin/listas-de-conferencia";

    private Guid _processo;

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    public async Task DisposeAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM selecao.processos_seletivos WHERE id = {_processo}");
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    }

    [Fact]
    public async Task Gravar_ItensDaLista_SubstituiOsAnterioresNaOrdemEComCondicoes()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (Guid processo, JsonArray fases) = await PreparoDaBancaComLista.PrepararAsync(fixture, cliente, Conta, id => _processo = id);
        ItemDeConferencia[] anteriores = await PreparoDaBancaComLista.LerItensAsync(fixture, processo);
        anteriores.Should().ContainSingle().Which.Chave.Valor.Should().Be("anterior");
        JsonArray itens = await CadastrarELerListaAsync(cliente);
        PreparoDaBancaComLista.Banca(fases)["itensDeConferencia"] = itens.DeepClone();
        await PreparoDaBancaComLista.GravarAsync(cliente, processo, fases, Conta);
        ConferirItens(await PreparoDaBancaComLista.LerItensAsync(fixture, processo), itens, anteriores);
    }

    [Fact]
    public async Task Gravar_NovamenteComAsMesmasChaves_ConservaOsIdsDosItens()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (Guid processo, JsonArray fases) = await PreparoDaBancaComLista.PrepararAsync(fixture, cliente, Conta, id => _processo = id);
        JsonArray itens = await CadastrarELerListaAsync(cliente);
        PreparoDaBancaComLista.Banca(fases)["itensDeConferencia"] = itens.DeepClone();
        await PreparoDaBancaComLista.GravarAsync(cliente, processo, fases, Conta);
        ItemDeConferencia[] antes = await PreparoDaBancaComLista.LerItensAsync(fixture, processo);
        await PreparoDaBancaComLista.GravarAsync(cliente, processo, fases, Conta);
        ItemDeConferencia[] depois = await PreparoDaBancaComLista.LerItensAsync(fixture, processo);
        antes.Should().HaveCount(2);
        antes.Should().OnlyContain(i => i.Id != Guid.Empty);
        depois.Select(i => (i.Chave.Valor, i.Id)).Should().Equal(antes.Select(i => (i.Chave.Valor, i.Id)));
    }

    private static async Task<JsonArray> CadastrarELerListaAsync(HttpClient cliente)
    {
        using HttpResponseMessage criada = await PreparoDaBancaComLista.EnviarAsync(cliente, HttpMethod.Post, Admin, CorpoDaLista(), Conta);
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid id = await criada.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage leitura = await PreparoDaBancaComLista.EnviarAsync(cliente, HttpMethod.Get, $"{Admin}/{id}", null, Conta);
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        JsonNode lista = (await leitura.Content.ReadFromJsonAsync<JsonNode>())!;
        return lista["itens"]!.AsArray();
    }

    private static object CorpoDaLista() => new
    {
        codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(),
        nome = "Lista fictícia",
        itens = new object[]
        {
            new { chave = "documento", texto = "Conferir documento", condicoes = new[] { new[] { new { dado = "QUILOMBOLA", operador = "IGUAL", valor = true } } } },
            new { chave = "declaracao", texto = "Conferir declaração", condicoes = new[] { new[] { new { dado = "QUILOMBOLA", operador = "IGUAL", valor = false } } } }
        }
    };

    private static void ConferirItens(ItemDeConferencia[] gravados, JsonArray lista, ItemDeConferencia[] anteriores)
    {
        lista.Should().HaveCount(2);
        gravados.Should().HaveCount(lista.Count);
        gravados.Select(i => i.Id).Should().NotIntersectWith(anteriores.Select(i => i.Id));
        for (int indice = 0; indice < lista.Count; indice++) ConferirItem(gravados[indice], lista[indice]!, indice);
    }

    private static void ConferirItem(ItemDeConferencia gravado, JsonNode esperado, int indice)
    {
        gravado.Id.Should().NotBeEmpty();
        gravado.Posicao.Should().Be(indice + 1);
        gravado.Chave.Valor.Should().Be(esperado["chave"]!.GetValue<string>());
        gravado.Texto.Should().Be(esperado["texto"]!.GetValue<string>());
        gravado.CondicoesDeclaradas.Should().BeTrue();
        ComparacaoDoItemDeConferencia condicao = gravado.Condicoes.Should().ContainSingle().Subject;
        JsonNode comparacao = esperado["condicoes"]![0]![0]!;
        condicao.Alternativa.Should().Be(1);
        condicao.Posicao.Should().Be(1);
        condicao.CodigoDoDado.Should().Be(comparacao["dado"]!.GetValue<string>());
        Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(condicao.Operador).Should().Be(comparacao["operador"]!.GetValue<string>());
        condicao.ValorBooleano.Should().Be(comparacao["valor"]!.GetValue<bool>());
    }
}
