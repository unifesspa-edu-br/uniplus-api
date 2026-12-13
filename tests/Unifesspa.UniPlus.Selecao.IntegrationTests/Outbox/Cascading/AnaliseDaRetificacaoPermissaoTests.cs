namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoPermissaoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Conta = "leandro.viana";

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);

    [Fact]
    public async Task Analisar_SoConfigurarNaUnidadeResponsavel_Retorna200()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_SoConfigurarNaUnidadeResponsavel_Retorna200));
        Guid unidade = await UnidadeAsync(id);
        await ConcederAsync(unidade, PermissaoSelecao.ProcessosConfigurar);
        using HttpRequestMessage pedido = await PedidoAsync(client, id);
        Identificar(pedido);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("nenhuma")]
    [InlineData("publicar")]
    [InlineData("outra")]
    public async Task Analisar_SemConfigurarNaUnidade_RetornaMesmo404AntesDoCorpo(string concessao)
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_SemConfigurarNaUnidade_RetornaMesmo404AntesDoCorpo));
        Guid unidade = await UnidadeAsync(id);
        if (concessao == "publicar") await ConcederAsync(unidade, PermissaoSelecao.ProcessosPublicar);
        if (concessao == "outra") await ConcederAsync(Guid.CreateVersion7(), PermissaoSelecao.ProcessosConfigurar);
        using HttpResponseMessage negado = await EnviarMalformadoAsync(client, id);
        using HttpResponseMessage inexistente = await EnviarMalformadoAsync(client, Guid.CreateVersion7());
        negado.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        string corpo = await negado.Content.ReadAsStringAsync();
        corpo.Should().Contain("Processo seletivo não encontrado.").And.NotContain(id.ToString()).And.NotContain(nameof(Analisar_SemConfigurarNaUnidade_RetornaMesmo404AntesDoCorpo));
        CamposDoProblema(corpo).Should().Be(CamposDoProblema(await inexistente.Content.ReadAsStringAsync()));
    }

    private async Task<Guid> UnidadeAsync(Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.ProcessosSeletivos.AsNoTracking().Where(p => p.Id == id).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
    }

    private async Task ConcederAsync(Guid unidade, PermissaoSelecao permissao)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [permissao.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Conta, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private static async Task<HttpResponseMessage> EnviarMalformadoAsync(HttpClient client, Guid id)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{id}/retificacoes/analise", UriKind.Relative));
        pedido.Content = new StringContent("{", Encoding.UTF8, "application/json");
        Identificar(pedido);
        return await client.SendAsync(pedido);
    }

    private static void Identificar(HttpRequestMessage pedido)
    {
        pedido.Headers.Remove(TestAuthHandler.RolesHeader);
        pedido.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
    }

    private static (string? Type, string? Title, int Status, string? Detail, string? Code) CamposDoProblema(string corpo)
    {
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement raiz = json.RootElement;
        return (raiz.GetProperty("type").GetString(), raiz.GetProperty("title").GetString(),
            raiz.GetProperty("status").GetInt32(), raiz.GetProperty("detail").GetString(), raiz.GetProperty("code").GetString());
    }
}
