namespace Unifesspa.UniPlus.Host.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

[Collection(MonolitoHostCollection.Name)]
public sealed class CopiaDaListaNaBancaDoRascunhoTests(MonolitoPostgresFixture fixture) : IAsyncLifetime
{
    private const string Conta = "teste.copia.lista.banca";
    private const string Admin = "/api/configuracao/admin/listas-de-conferencia";

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);

    [Fact]
    public async Task Gravar_ItensDaLista_SubstituiOsAnterioresNaOrdemEComCondicoes()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (Guid processo, JsonArray fases) = await PrepararAsync(cliente);
        ItemDeConferencia[] anteriores = await LerItensAsync(processo);
        anteriores.Should().ContainSingle().Which.Chave.Valor.Should().Be("anterior");
        JsonArray itens = await CadastrarELerListaAsync(cliente);
        Banca(fases)["itensDeConferencia"] = itens.DeepClone();
        await GravarAsync(cliente, processo, fases);
        ConferirItens(await LerItensAsync(processo), itens, anteriores);
    }

    [Fact]
    public async Task Gravar_NovamenteComAsMesmasChaves_ConservaOsIdsDosItens()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (Guid processo, JsonArray fases) = await PrepararAsync(cliente);
        JsonArray itens = await CadastrarELerListaAsync(cliente);
        Banca(fases)["itensDeConferencia"] = itens.DeepClone();
        await GravarAsync(cliente, processo, fases);
        ItemDeConferencia[] antes = await LerItensAsync(processo);
        await GravarAsync(cliente, processo, fases);
        ItemDeConferencia[] depois = await LerItensAsync(processo);
        antes.Should().HaveCount(2);
        antes.Should().OnlyContain(i => i.Id != Guid.Empty);
        depois.Select(i => (i.Chave.Valor, i.Id)).Should().Equal(antes.Select(i => (i.Chave.Valor, i.Id)));
    }

    private async Task<(Guid Processo, JsonArray Fases)> PrepararAsync(HttpClient cliente)
    {
        (Guid processo, Guid fase, Guid tipo) = await SemearAsync();
        JsonArray fases = CriarCronograma(fase, tipo);
        await GravarAsync(cliente, processo, fases);
        ItemDeConferencia[] anteriores = await LerItensAsync(processo);
        anteriores.Should().ContainSingle();
        Banca(fases)["id"] = await LerIdDaBancaAsync(processo);
        return (processo, fases);
    }

    private async Task<(Guid Processo, Guid Fase, Guid Tipo)> SemearAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid fase = (await banco.TiposFase.AsNoTracking().ToListAsync()).Single(f => f.Codigo.Valor == "RESULTADO_FINAL").Id;
        Guid tipo = (await banco.TiposBanca.AsNoTracking().ToListAsync()).Single(b => b.Codigo == TipoDeBanca.Entrevista).Id;
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar($"ps-{Guid.NewGuid():N}");
        banco.Add(processo);
        await banco.SaveChangesAsync();
        await ConcederAsync(processo.UnidadeAdministradoraOrigemId);
        return (processo.Id, fase, tipo);
    }

    private async Task ConcederAsync(Guid unidade)
    {
        IServiceProvider servicos = fixture.Factory.Services;
        Guid config = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoConfiguracao.ListasDeConferenciaManter.Codigo, PermissaoConfiguracao.ListasDeConferenciaConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, Conta, config, EscopoDaConcessao.DaInstituicao());
        Guid selecao = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoSelecao.ProcessosConfigurar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, Conta, selecao, EscopoDaConcessao.DaUnidade(unidade));
    }

    private static JsonArray CriarCronograma(Guid fase, Guid tipo) =>
        new(new JsonObject
        {
            ["ordem"] = 1, ["tipoFaseId"] = fase, ["noMesmoMomentoDaAnterior"] = false,
            ["inicio"] = "2027-03-01T00:00:00Z", ["fim"] = "2027-03-02T00:00:00Z",
            ["produtos"] = new JsonArray(), ["bancasRequeridas"] = new JsonArray(new JsonObject
            {
                ["tipoBancaId"] = tipo, ["categoriasDocumentoIds"] = new JsonArray(),
                ["itensDeConferencia"] = new JsonArray(new JsonObject { ["chave"] = "anterior", ["texto"] = "Item anterior" })
            })
        });

    private static JsonNode Banca(JsonArray fases) => fases[0]!["bancasRequeridas"]![0]!;

    private static async Task<JsonArray> CadastrarELerListaAsync(HttpClient cliente)
    {
        using HttpResponseMessage criada = await EnviarAsync(cliente, HttpMethod.Post, Admin, CorpoDaLista());
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid id = await criada.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage leitura = await EnviarAsync(cliente, HttpMethod.Get, $"{Admin}/{id}", null);
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        JsonNode lista = (await leitura.Content.ReadFromJsonAsync<JsonNode>())!;
        return lista["itens"]!.AsArray();
    }

    private static object CorpoDaLista() => new
    {
        codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), nome = "Lista fictícia",
        itens = new object[]
        {
            new { chave = "documento", texto = "Conferir documento", condicoes = new[] { new[] { new { codigoDoDado = "QUILOMBOLA", operador = "IGUAL", valor = true } } } },
            new { chave = "declaracao", texto = "Conferir declaração", condicoes = new[] { new[] { new { codigoDoDado = "QUILOMBOLA", operador = "IGUAL", valor = false } } } }
        }
    };

    private static async Task GravarAsync(HttpClient cliente, Guid processo, JsonArray fases)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Put, $"/api/selecao/processos-seletivos/{processo}/cronograma-fases", fases);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string rota, object? corpo)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    private async Task<Guid> LerIdDaBancaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo lido = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas).SingleAsync(p => p.Id == processo);
        return lido.IdentidadesDasBancas.Single().Id;
    }

    private async Task<ItemDeConferencia[]> LerItensAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo lido = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas)
            .ThenInclude(b => b.ItensDeConferencia).ThenInclude(i => i.Condicoes).AsSplitQuery().SingleAsync(p => p.Id == processo);
        return [.. lido.IdentidadesDasBancas.Single().ItensDeConferencia.OrderBy(i => i.Posicao)];
    }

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
        condicao.CodigoDoDado.Should().Be(comparacao["codigoDoDado"]!.GetValue<string>());
        Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(condicao.Operador).Should().Be(comparacao["operador"]!.GetValue<string>());
        condicao.ValorBooleano.Should().Be(comparacao["valor"]!.GetValue<bool>());
    }
}
