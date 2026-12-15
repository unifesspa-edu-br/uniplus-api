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
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class RecusasDaComposicaoEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("incluir")]
    [InlineData("retirar")]
    [InlineData("obter")]
    public async Task Operacao_SemPermissao_Retorna404SemAlterarComposicao(string operacao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        Guid[] antes = await DesignacoesAsync(cenario);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(cliente, operacao, cenario, cenario.Banca.BancaId,
            cenario.Presidencia.Id, Guid.NewGuid().ToString());

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DesignacoesAsync(cenario)).Should().Equal(antes);
    }

    [Theory]
    [InlineData("incluir")]
    [InlineData("retirar")]
    [InlineData("obter")]
    public async Task Operacao_BancaDeOutroProcesso_RetornaMesmaRecusaDaInexistente(string operacao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        await using CenarioDeDesignacaoParaAutorizacao outro = await CriarCenarioAsync();
        Guid[] antes = await DesignacoesAsync(outro);
        string conta = await ConcederAsync(operacao);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage outra = await EnviarAsync(cliente, operacao, cenario, outro.Banca.BancaId, outro.Presidencia.Id, conta);
        using HttpResponseMessage inexistente = await EnviarAsync(cliente, operacao, cenario, Guid.NewGuid(), outro.Presidencia.Id, conta);

        outra.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(outra.StatusCode);
        await ConferirMesmoCodigoETituloAsync(outra, inexistente);
        (await DesignacoesAsync(outro)).Should().Equal(antes);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"emissor\":null,\"contaId\":null,\"titularidade\":null,\"funcao\":null}")]
    public async Task Incluir_CamposAusentesOuNulos_RespeitaAcessoEAcumulaRecusas(string json)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage negada = await EnviarInclusaoInvalidaAsync(cliente, cenario, Guid.NewGuid().ToString(), json);
        negada.StatusCode.Should().Be(HttpStatusCode.NotFound);
        string conta = await ConcederAsync("incluir");
        using HttpResponseMessage permitida = await EnviarInclusaoInvalidaAsync(cliente, cenario, conta, json);
        permitida.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string corpo = await permitida.Content.ReadAsStringAsync();
        foreach (string campo in new[] { "emissor", "contaId", "vigenteDe", "titularidade", "funcao" })
        { corpo.Should().Contain(campo); }
    }

    private static async Task<HttpResponseMessage> EnviarInclusaoInvalidaAsync(HttpClient cliente,
        CenarioDeDesignacaoParaAutorizacao cenario, string conta, string json)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(CaminhoDa("incluir", cenario, cenario.Banca.BancaId, Guid.Empty), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        return await cliente.SendAsync(pedido);
    }

    private static async Task ConferirMesmoCodigoETituloAsync(HttpResponseMessage esperada, HttpResponseMessage obtida)
    {
        using JsonDocument corpoEsperado = JsonDocument.Parse(await esperada.Content.ReadAsStringAsync());
        using JsonDocument corpoObtido = JsonDocument.Parse(await obtida.Content.ReadAsStringAsync());
        TextoDoCorpo(corpoEsperado, "code").Should().Be(TextoDoCorpo(corpoObtido, "code"));
        TextoDoCorpo(corpoEsperado, "title").Should().Be(TextoDoCorpo(corpoObtido, "title"));
    }

    private static string? TextoDoCorpo(JsonDocument corpo, string propriedade) => corpo.RootElement.GetProperty(propriedade).GetString();

    private static async Task<Guid[]> DesignacoesAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        cenario.Contexto.ChangeTracker.Clear();
        return await cenario.Contexto.Set<DesignacaoNaBanca>().Where(d => d.BancaId == cenario.Banca.BancaId)
            .OrderBy(d => d.Id).Select(d => d.Id).ToArrayAsync();
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string operacao,
        CenarioDeDesignacaoParaAutorizacao cenario, Guid banca, Guid designacao, string conta)
    {
        using HttpRequestMessage pedido = new(MetodoDa(operacao), new Uri(CaminhoDa(operacao, cenario, banca, designacao), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        if (operacao == "incluir") { PrepararInclusao(pedido); }
        return await cliente.SendAsync(pedido);
    }

    private static string CaminhoDa(string operacao, CenarioDeDesignacaoParaAutorizacao cenario, Guid banca, Guid designacao)
    {
        string raiz = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.Banca.FaseId}/bancas/{banca}";
        return operacao switch
        {
            "incluir" => $"{raiz}/designacoes",
            "retirar" => $"{raiz}/designacoes/{designacao}",
            _ => $"{raiz}/composicao",
        };
    }

    private static HttpMethod MetodoDa(string operacao) =>
        operacao == "incluir" ? HttpMethod.Post : operacao == "retirar" ? HttpMethod.Delete : HttpMethod.Get;

    private static void PrepararInclusao(HttpRequestMessage pedido)
    {
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { emissor = "emissor", contaId = Guid.NewGuid().ToString(), nome = "Integrante", titularidade = "TITULAR", funcao = "INTEGRANTE", vigenteDe = DateTimeOffset.UtcNow, vigenteAte = (DateTimeOffset?)null });
    }

    private async Task<string> ConcederAsync(string operacao)
    {
        string conta = Guid.NewGuid().ToString();
        string permissao = operacao == "obter" ? PermissaoSelecao.BancasConsultar.Codigo : PermissaoSelecao.BancasDesignar.Codigo;
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, permissao);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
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
}
