namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Net;
using System.Net.Http.Headers;
using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AcessoAoParecerEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Decidir_SemIdentidade_RecusaAntesDeLerCorpo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        using HttpResponseMessage resposta = await EnviarAsync(c.ProcessoId, c.Banca.FaseId, c.Banca.BancaId, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Decidir_SemPermissaoNaBanca_RespondeNaoEncontradoSemLerOCorpo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        string conta = Guid.NewGuid().ToString();
        await c.DesignarAsync(c.Banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        using HttpResponseMessage resposta = await EnviarAsync(c.ProcessoId, c.Banca.FaseId, c.Banca.BancaId, conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Decidir_ProcessoInexistente_RecusaAntesDeLerCorpo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        string conta = await ConcederAsync();
        using HttpResponseMessage resposta = await EnviarAsync(Guid.NewGuid(), c.Banca.FaseId, c.Banca.BancaId, conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Decidir_BancaInexistente_RecusaAntesDeLerCorpo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        string conta = await ConcederAsync();
        using HttpResponseMessage resposta = await EnviarAsync(c.ProcessoId, c.Banca.FaseId, Guid.NewGuid(), conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private async Task<HttpResponseMessage> EnviarAsync(Guid processoId, Guid faseId, Guid bancaId, string? conta)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/fases/{faseId}/bancas/{bancaId}/decisoes-da-homologacao", UriKind.Relative));
        pedido.Content = new StringContent("{", Encoding.UTF8, "application/json");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (conta is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        }
        return await cliente.SendAsync(pedido);
    }
}
