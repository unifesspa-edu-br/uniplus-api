namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class RevogacaoDaDesignacaoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Revogar_PresidenciaComSubstituicaoEmCurso_EncerraNoInstanteDaRevogacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        await cenario.SubstituirAsync(agora.AddHours(-2), periodo: PeriodoDaSubstituicao.Criar(agora.AddHours(-1), agora.AddHours(1)));
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await EnviarAsync(cliente, cenario, cenario.Presidencia.Id, conta, Guid.NewGuid().ToString());

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        cenario.Contexto.ChangeTracker.Clear();
        DesignacaoNaBanca designacao = await cenario.Contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == cenario.Presidencia.Id);
        SubstituicaoNaBanca substituicao = await cenario.Contexto.Set<SubstituicaoNaBanca>().SingleAsync(s => s.DesignacaoSubstituidaId == designacao.Id);
        designacao.RevogadaEm.Should().NotBeNull();
        substituicao.EncerradaEm.Should().Be(designacao.RevogadaEm!.Value);
    }

    [Fact]
    public async Task Revogar_SemPermissao_Retorna404SemConsultarComposicaoOuAlterarDesignacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        IComposicaoDaBancaRepository repositorio = Substitute.For<IComposicaoDaBancaRepository>();
        await using WebApplicationFactory<HostAssemblyMarker> api = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => repositorio))));
        using HttpClient cliente = api.CreateClient();

        using HttpResponseMessage resposta = await EnviarAsync(cliente, cenario, cenario.Presidencia.Id, Guid.NewGuid().ToString(), Guid.NewGuid().ToString());

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await repositorio.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default, default, default, default);
        cenario.Contexto.ChangeTracker.Clear();
        DesignacaoNaBanca designacao = await cenario.Contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == cenario.Presidencia.Id);
        designacao.RevogadaEm.Should().BeNull();
        designacao.VigenteEm(DateTimeOffset.UtcNow).Should().BeTrue();
    }

    [Fact]
    public async Task Revogar_MesmaChave_ReproduzRespostaGuardada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        string conta = await ConcederAsync();
        string chave = Guid.NewGuid().ToString();
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage primeira = await EnviarAsync(cliente, cenario, cenario.Presidencia.Id, conta, chave);
        using HttpResponseMessage segunda = await EnviarAsync(cliente, cenario, cenario.Presidencia.Id, conta, chave);

        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(primeira.StatusCode);
        (await segunda.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        primeira.Headers.Contains("Idempotency-Replayed").Should().BeFalse();
        segunda.Headers.Contains("Idempotency-Replayed").Should().BeTrue();
    }

    [Fact]
    public async Task Revogar_SemChave_RecusaSemAlterarDesignacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await EnviarAsync(cliente, cenario, cenario.Presidencia.Id, conta, null);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.idempotency.key_ausente");
        cenario.Contexto.ChangeTracker.Clear();
        (await cenario.Contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == cenario.Presidencia.Id)).RevogadaEm.Should().BeNull();
    }

    [Fact]
    public async Task Revogar_DesignacaoDeOutraBanca_RetornaMesmaRecusaDaInexistente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        await using CenarioDeDesignacaoParaAutorizacao outro = await CriarCenarioAsync();
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage deOutraBanca = await EnviarAsync(cliente, cenario, outro.Presidencia.Id, conta, Guid.NewGuid().ToString());
        using HttpResponseMessage inexistente = await EnviarAsync(cliente, cenario, Guid.NewGuid(), conta, Guid.NewGuid().ToString());

        deOutraBanca.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(deOutraBanca.StatusCode);
        await ConferirMesmaRecusaAsync(deOutraBanca, inexistente);
        outro.Contexto.ChangeTracker.Clear();
        (await outro.Contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == outro.Presidencia.Id)).RevogadaEm.Should().BeNull();
    }

    private static async Task ConferirMesmaRecusaAsync(HttpResponseMessage primeira, HttpResponseMessage segunda)
    {
        using JsonDocument corpoPrimeira = JsonDocument.Parse(await primeira.Content.ReadAsStringAsync());
        using JsonDocument corpoSegunda = JsonDocument.Parse(await segunda.Content.ReadAsStringAsync());
        corpoPrimeira.RootElement.GetProperty("code").GetString().Should().Be(corpoSegunda.RootElement.GetProperty("code").GetString());
        corpoPrimeira.RootElement.GetProperty("title").GetString().Should().Be(corpoSegunda.RootElement.GetProperty("title").GetString());
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarCenarioAsync() =>
        CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, diasDeVigencia: 3650);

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
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, CenarioDeDesignacaoParaAutorizacao cenario, Guid designacaoId, string conta, string? chave)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.Banca.FaseId}/bancas/{cenario.Banca.BancaId}/designacoes/{designacaoId}/revogacao", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        if (chave is not null)
        {
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        }

        return await cliente.SendAsync(pedido);
    }
}
