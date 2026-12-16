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

internal static class PreparoDaBancaComLista
{
    internal static async Task<(Guid Processo, JsonArray Fases)> PrepararAsync(MonolitoPostgresFixture fixture, HttpClient cliente, string conta, Action<Guid> registrarProcesso)
    {
        (Guid processo, Guid fase, Guid tipo) = await SemearAsync(fixture, conta, registrarProcesso);
        JsonArray fases = CriarCronograma(fase, tipo);
        await GravarAsync(cliente, processo, fases, conta);
        ItemDeConferencia[] anteriores = await LerItensAsync(fixture, processo);
        anteriores.Should().ContainSingle();
        Banca(fases)["id"] = await LerIdDaBancaAsync(fixture, processo);
        return (processo, fases);
    }

    private static async Task<(Guid Processo, Guid Fase, Guid Tipo)> SemearAsync(MonolitoPostgresFixture fixture, string conta, Action<Guid> registrarProcesso)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid fase = (await banco.TiposFase.AsNoTracking().ToListAsync()).Single(f => f.Codigo.Valor == "RESULTADO_FINAL").Id;
        Guid tipo = (await banco.TiposBanca.AsNoTracking().ToListAsync()).Single(b => b.Codigo == TipoDeBanca.Entrevista).Id;
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar($"ps-{Guid.NewGuid():N}");
        registrarProcesso(processo.Id);
        banco.Add(processo);
        await banco.SaveChangesAsync();
        await ConcederAsync(fixture, conta, processo.UnidadeAdministradoraOrigemId);
        return (processo.Id, fase, tipo);
    }

    private static async Task ConcederAsync(MonolitoPostgresFixture fixture, string conta, Guid unidade)
    {
        IServiceProvider servicos = fixture.Factory.Services;
        Guid config = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoConfiguracao.ListasDeConferenciaManter.Codigo, PermissaoConfiguracao.ListasDeConferenciaConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, conta, config, EscopoDaConcessao.DaInstituicao());
        Guid selecao = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoSelecao.ProcessosConfigurar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, conta, selecao, EscopoDaConcessao.DaUnidade(unidade));
    }

    private static JsonArray CriarCronograma(Guid fase, Guid tipo) =>
        new(new JsonObject
        {
            ["ordem"] = 1,
            ["tipoFaseId"] = fase,
            ["noMesmoMomentoDaAnterior"] = false,
            ["inicio"] = "2027-03-01T00:00:00Z",
            ["fim"] = "2027-03-02T00:00:00Z",
            ["produtos"] = new JsonArray(),
            ["bancasRequeridas"] = new JsonArray(CriarBanca(tipo, new JsonArray(new JsonObject { ["chave"] = "anterior", ["texto"] = "Item anterior" })))
        });

    internal static JsonObject CriarBanca(Guid tipo, JsonArray itens) => new()
    {
        ["tipoBancaId"] = tipo,
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["categoriasDocumentoIds"] = new JsonArray(),
        ["itensDeConferencia"] = itens.DeepClone()
    };

    internal static JsonNode Banca(JsonArray fases) => fases[0]!["bancasRequeridas"]![0]!;

    internal static async Task GravarAsync(HttpClient cliente, Guid processo, JsonArray fases, string conta)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Put, $"/api/selecao/processos-seletivos/{processo}/cronograma-fases", fases, conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string rota, object? corpo, string conta)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<Guid> LerIdDaBancaAsync(MonolitoPostgresFixture fixture, Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo lido = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas).SingleAsync(p => p.Id == processo);
        return lido.IdentidadesDasBancas.Single().Id;
    }

    internal static async Task<ItemDeConferencia[]> LerItensAsync(MonolitoPostgresFixture fixture, Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo lido = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas)
            .ThenInclude(b => b.ItensDeConferencia).ThenInclude(i => i.Condicoes).AsSplitQuery().SingleAsync(p => p.Id == processo);
        return [.. lido.IdentidadesDasBancas.Single().ItensDeConferencia.OrderBy(i => i.Posicao)];
    }

}
