namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class IntegrantesNaComposicaoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task IncluirERetirar_DesignacaoEmMontagem_PersisteERemoveLinha()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, diasDeVigencia: 3650);
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        string caminho = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.Banca.FaseId}/bancas/{cenario.Banca.BancaId}/designacoes";
        Guid pessoa = (await cenario.IncluirNaPortariaAsync(new("emissor", Guid.NewGuid().ToString(), "Integrante"), cenario.Banca.BancaId)).Id;
        Guid id = await IncluirAsync(cliente, caminho, conta, pessoa);
        cenario.Contexto.ChangeTracker.Clear();
        (await cenario.Contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == id)).DesignadaEm.Should().BeNull();
        using HttpRequestMessage retirada = CriarPedido(HttpMethod.Delete, $"{caminho}/{id}", conta);
        using HttpResponseMessage removida = await cliente.SendAsync(retirada);
        removida.StatusCode.Should().Be(HttpStatusCode.NoContent, await removida.Content.ReadAsStringAsync());
        cenario.Contexto.ChangeTracker.Clear();
        (await cenario.Contexto.Set<DesignacaoNaBanca>().AnyAsync(d => d.Id == id)).Should().BeFalse();
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private static async Task<Guid> IncluirAsync(HttpClient cliente, string caminho, string conta, Guid pessoaDaPortariaId)
    {
        using HttpRequestMessage inclusao = CriarPedido(HttpMethod.Post, caminho, conta);
        inclusao.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        inclusao.Content = JsonContent.Create(new { pessoaDaPortariaId, titularidade = "TITULAR", funcao = "INTEGRANTE", vigenteDe = DateTimeOffset.UtcNow, vigenteAte = (DateTimeOffset?)null });
        using HttpResponseMessage criada = await cliente.SendAsync(inclusao);
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        return await criada.Content.ReadFromJsonAsync<Guid>();
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }

    private static HttpRequestMessage CriarPedido(HttpMethod metodo, string caminho, string conta)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(caminho, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return pedido;
    }
}
