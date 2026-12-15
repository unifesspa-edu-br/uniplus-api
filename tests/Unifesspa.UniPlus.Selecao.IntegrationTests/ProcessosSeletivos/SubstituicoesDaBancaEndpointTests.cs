namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class SubstituicoesDaBancaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task RegistrarEAntecipar_SubstituicaoVigente_DevolveIdEEncerra()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage criada = await EnviarAsync(cliente, c, conta, "substituicoes", Pedido(c));
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        string corpo = await criada.Content.ReadAsStringAsync();
        corpo.Should().NotContain("motivo reservado");
        Guid id = JsonSerializer.Deserialize<Guid>(corpo);
        await ConferirComposicaoAsync(cliente, c, conta, id);
        await ConferirAntecipacaoAsync(cliente, c, conta, id);
    }

    private static async Task ConferirComposicaoAsync(HttpClient cliente, CenarioDeDesignacaoParaAutorizacao c, string conta, Guid id)
    {
        using HttpRequestMessage consulta = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{c.ProcessoId}/fases/{c.Banca.FaseId}/bancas/{c.Banca.BancaId}/composicao", UriKind.Relative));
        consulta.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        consulta.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        using HttpResponseMessage consultada = await cliente.SendAsync(consulta);
        consultada.StatusCode.Should().Be(HttpStatusCode.OK);
        string json = await consultada.Content.ReadAsStringAsync();
        using JsonDocument composicao = JsonDocument.Parse(json);
        composicao.RootElement.GetProperty("substituicoes")[0].GetProperty("id").GetGuid().Should().Be(id);
        json.Should().NotContain("motivo").And.NotContain("emissor").And.NotContain("conta");
    }

    private static async Task ConferirAntecipacaoAsync(HttpClient cliente, CenarioDeDesignacaoParaAutorizacao c, string conta, Guid id)
    {
        using HttpResponseMessage encerrada = await EnviarAsync(cliente, c, conta, $"substituicoes/{id}/antecipacao-do-fim", null);
        encerrada.StatusCode.Should().Be(HttpStatusCode.NoContent, await encerrada.Content.ReadAsStringAsync());
        using HttpResponseMessage novamente = await EnviarAsync(cliente, c, conta, $"substituicoes/{id}/antecipacao-do-fim", null);
        novamente.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using HttpResponseMessage inexistente = await EnviarAsync(cliente, c, conta, $"substituicoes/{Guid.NewGuid()}/antecipacao-do-fim", null);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Registrar_PeriodoEMotivoInvalidos_AcumulaSemExporMotivo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        using HttpResponseMessage resposta = await EnviarAsync(cliente, c, conta, "substituicoes", new
        {
            designacaoSubstituidaId = c.Presidencia.Id,
            designacaoSubstitutaId = c.VicePresidencia.Id,
            inicio = agora,
            fim = agora,
            motivo = "motivo\0reservado"
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string texto = await resposta.Content.ReadAsStringAsync();
        texto.Should().Contain("periodo_da_substituicao_invalido").And.Contain("motivo_invalido");
        texto.Should().NotContain("reservado");
    }

    [Fact]
    public async Task Operacoes_SemPermissao_RetornamNaoEncontrado()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        string conta = Guid.NewGuid().ToString();
        using HttpResponseMessage registro = await EnviarAsync(cliente, c, conta, "substituicoes", Pedido(c));
        using HttpResponseMessage antecipacao = await EnviarAsync(cliente, c, conta, $"substituicoes/{Guid.NewGuid()}/antecipacao-do-fim", null);
        registro.StatusCode.Should().Be(HttpStatusCode.NotFound);
        antecipacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Operacoes_BancaDeOutroProcesso_RetornamNaoEncontrado()
    {
        await using CenarioDeDesignacaoParaAutorizacao banca = await CriarAsync();
        await using CenarioDeDesignacaoParaAutorizacao outroProcesso = await CriarAsync();
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage criada = await EnviarAsync(cliente, banca, conta, "substituicoes", Pedido(banca));
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid id = JsonSerializer.Deserialize<Guid>(await criada.Content.ReadAsStringAsync());
        using HttpResponseMessage registro = await EnviarAsync(cliente, outroProcesso, conta, "substituicoes", Pedido(banca), banca.Banca.BancaId);
        using HttpResponseMessage antecipacao = await EnviarAsync(cliente, outroProcesso, conta, $"substituicoes/{id}/antecipacao-do-fim", null, banca.Banca.BancaId);
        registro.StatusCode.Should().Be(HttpStatusCode.NotFound);
        antecipacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static object Pedido(CenarioDeDesignacaoParaAutorizacao c) => new
    {
        designacaoSubstituidaId = c.Presidencia.Id,
        designacaoSubstitutaId = c.VicePresidencia.Id,
        inicio = DateTimeOffset.UtcNow.AddMinutes(-1),
        fim = DateTimeOffset.UtcNow.AddHours(1),
        motivo = "motivo reservado"
    };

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
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo, PermissaoSelecao.BancasConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, CenarioDeDesignacaoParaAutorizacao c,
        string conta, string caminho, object? corpo, Guid? bancaId = null)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{c.ProcessoId}/fases/{c.Banca.FaseId}/bancas/{bancaId ?? c.Banca.BancaId}/{caminho}", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (corpo is not null) { pedido.Content = JsonContent.Create(corpo); }
        return await cliente.SendAsync(pedido);
    }
}
