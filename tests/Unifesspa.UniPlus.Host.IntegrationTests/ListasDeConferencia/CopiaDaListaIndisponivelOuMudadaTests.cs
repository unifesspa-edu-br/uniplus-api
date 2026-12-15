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
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

[Collection(MonolitoHostCollection.Name)]
public sealed class CopiaDaListaIndisponivelOuMudadaTests(MonolitoPostgresFixture fixture) : IAsyncLifetime
{
    private const string Conta = "teste.lista.mudada.banca";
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
    public async Task AlterarEDesativar_ListaCopiada_ConservaItensDaBancaNoBanco()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (Guid processo, Guid fase, Guid tipo) = await SemearAsync();
        Guid lista = await CadastrarAsync(cliente);
        JsonArray itens = await LerListaAsync(cliente, lista);
        await GravarAsync(cliente, processo, fase, tipo, itens);
        string antes = await LerItensAsync(processo);
        await AlterarAsync(cliente, lista);
        (await LerItensAsync(processo)).Should().Be(antes);
        await DesativarAsync(cliente, lista);
        (await LerItensAsync(processo)).Should().Be(antes);
    }

    private async Task<(Guid Processo, Guid Fase, Guid Tipo)> SemearAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid fase = (await banco.TiposFase.AsNoTracking().ToListAsync()).Single(f => f.Codigo.Valor == "RESULTADO_FINAL").Id;
        Guid tipo = (await banco.TiposBanca.AsNoTracking().ToListAsync()).Single(b => b.Codigo == TipoDeBanca.Entrevista).Id;
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar($"ps-{Guid.NewGuid():N}");
        _processo = processo.Id;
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

    private static async Task<Guid> CadastrarAsync(HttpClient cliente)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Post, Admin, new
        {
            codigo = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(),
            nome = "Lista fictícia",
            itens = new[] { new { chave = "documento", texto = "Conferir documento" } }
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return await resposta.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<JsonArray> LerListaAsync(HttpClient cliente, Guid id)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Get, $"{Admin}/{id}", null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonNode lista = (await resposta.Content.ReadFromJsonAsync<JsonNode>())!;
        return lista["itens"]!.AsArray();
    }

    private static async Task GravarAsync(HttpClient cliente, Guid processo, Guid fase, Guid tipo, JsonArray itens)
    {
        JsonArray fases = CriarCronograma(fase, tipo, itens);
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Put, $"/api/selecao/processos-seletivos/{processo}/cronograma-fases", fases);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static JsonArray CriarCronograma(Guid fase, Guid tipo, JsonArray itens) =>
        new(new JsonObject
        {
            ["ordem"] = 1,
            ["tipoFaseId"] = fase,
            ["noMesmoMomentoDaAnterior"] = false,
            ["inicio"] = "2027-03-01T00:00:00Z",
            ["fim"] = "2027-03-02T00:00:00Z",
            ["produtos"] = new JsonArray(),
            ["bancasRequeridas"] = new JsonArray(new JsonObject
            {
                ["tipoBancaId"] = tipo,
                ["categoriasDocumentoIds"] = new JsonArray(),
                ["itensDeConferencia"] = itens.DeepClone()
            })
        });

    private static async Task AlterarAsync(HttpClient cliente, Guid lista)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Put, $"{Admin}/{lista}", new
        {
            nome = "Lista alterada",
            itens = new[] { new { chave = "outro", texto = "Outro item" } }
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        JsonArray itens = await LerListaAsync(cliente, lista);
        itens.Should().ContainSingle().Which!["chave"]!.GetValue<string>().Should().Be("outro");
    }

    private static async Task DesativarAsync(HttpClient cliente, Guid lista)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Delete, $"{Admin}/{lista}", null);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        using HttpResponseMessage consulta = await EnviarAsync(cliente, HttpMethod.Get, $"{Admin}/{lista}", null);
        JsonNode cadastro = (await consulta.Content.ReadFromJsonAsync<JsonNode>())!;
        cadastro["ativo"]!.GetValue<bool>().Should().BeFalse();
    }

    private async Task<string> LerItensAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo lido = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas)
            .ThenInclude(b => b.ItensDeConferencia).ThenInclude(i => i.Condicoes).AsSplitQuery().SingleAsync(p => p.Id == processo);
        ItemDeConferencia item = lido.IdentidadesDasBancas.Single().ItensDeConferencia.Should().ContainSingle().Subject;
        item.Chave.Valor.Should().Be("documento");
        return System.Text.Json.JsonSerializer.Serialize(new { item.Id, item.Posicao, Chave = item.Chave.Valor, item.Texto, item.CondicoesDeclaradas, item.Condicoes });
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
}
