namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// A consulta de capacidades pela banca responde com a permissão efetiva, a designação, a função e o termo da pessoa, no
/// mesmo recurso da banca dos atos do INEP, e não grava registro de acesso: com o registro indisponível ela segue respondendo.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class CapacidadesNaBancaEndpointTests(CascadingFixture fixture)
{
    private static readonly SemaphoreSlim Trava = new(1, 1);
    private static Publicado? _publicado;

    private async Task<Publicado> PublicadoAsync()
    {
        await Trava.WaitAsync();
        try
        {
            return _publicado ??= await SemearEPublicarAsync(fixture);
        }
        finally
        {
            Trava.Release();
        }
    }

    /// <summary>Um processo sem designação alguma: a banca admite uma só presidência vigente, e o teste que designa uma parte dele.</summary>
    private Task<Publicado> ProcessoLivreAsync() => SemearEPublicarSemDesignacaoAsync(fixture);

    private static string Rota(Guid processoId) => $"/api/selecao/processos-seletivos/{processoId}/capacidades-na-banca";

    private static string NovaConta() => $"capacidades.{Guid.NewGuid():N}";

    private async Task ConcederNaUnidadeDaFaseAsync(string conta, params PermissaoSelecao[] permissoes)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [.. permissoes.Select(static p => p.Codigo)]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    private static HttpRequestMessage Requisicao(string conta, string rota)
    {
        HttpRequestMessage request = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return request;
    }

    private async Task<HttpResponseMessage> ConsultarAsync(string conta, Guid processoId)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        return await client.SendAsync(Requisicao(conta, Rota(processoId)));
    }

    private static async Task<(bool Gerar, bool Importar, bool ConsultarRetorno, bool ConsultarEnvios, bool ResolverConflito, bool Decidir)> LerAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement raiz = json.RootElement;
        return (raiz.GetProperty("gerarEnvioAoInep").GetBoolean(), raiz.GetProperty("importarRetornoDoInep").GetBoolean(),
            raiz.GetProperty("consultarRetornoDoInep").GetBoolean(), raiz.GetProperty("consultarEnviosDoInep").GetBoolean(),
            raiz.GetProperty("resolverConflitoDoInep").GetBoolean(), raiz.GetProperty("decidirHomologacao").GetBoolean());
    }

    private Task<DesignacaoNaBanca> DesignarAsync(string conta, Publicado p, FuncaoNaBanca funcao) =>
        ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, p.ProcessoId, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), funcao);

    [Fact]
    public async Task Consultar_TitularDaHomologacao_ListaBancaAceitaNoParecer()
    {
        await using CenarioDoParecerDaBanca cenario = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario.Conta, cenario.ProcessoId);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("decidirHomologacao").GetBoolean().Should().BeTrue();
        JsonElement[] bancas = [.. json.RootElement.GetProperty("bancasDeHomologacao").EnumerateArray()];
        bancas.Should().ContainSingle();
        bancas[0].GetProperty("faseId").GetGuid().Should().Be(cenario.FaseId);
        bancas[0].GetProperty("bancaId").GetGuid().Should().Be(cenario.BancaId);
        bancas[0].GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
        await ConferirParecerAsync(cenario);
    }

    private static async Task ConferirParecerAsync(CenarioDoParecerDaBanca cenario)
    {
        Guid inscricao = (await cenario.CriarInscricoesAsync(1)).Single();
        string pedido = JsonSerializer.Serialize(new { resultado = "INDEFERIDA", motivoId = cenario.MotivoDesfavoravelId, inscricaoIds = new[] { inscricao } });
        using HttpResponseMessage parecer = await cenario.PostarAsync(pedido, Guid.NewGuid().ToString());
        parecer.StatusCode.Should().Be(HttpStatusCode.OK, await parecer.Content.ReadAsStringAsync());
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }

    [Fact(DisplayName = "a presidência com as quatro concessões do INEP pode gerar, importar e consultar; sem concessão para homologar, não pode decidir")]
    public async Task Presidencia_ComTodasAsConcessoes()
    {
        Publicado p = await ProcessoLivreAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.NotasEnemImportar,
            PermissaoSelecao.LotesDoRetornoDoInepConsultar, PermissaoSelecao.EnviosDoInepConsultar);
        await DesignarAsync(conta, p, FuncaoNaBanca.Presidencia);

        using HttpResponseMessage resposta = await ConsultarAsync(conta, p.ProcessoId);

        (await LerAsync(resposta)).Should().Be((true, true, true, true, false, false));
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact(DisplayName = "o integrante designado só consulta, mesmo com a concessão de gerar e de importar")]
    public async Task Integrante_SoConsulta()
    {
        Publicado p = await PublicadoAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.NotasEnemImportar,
            PermissaoSelecao.LotesDoRetornoDoInepConsultar, PermissaoSelecao.EnviosDoInepConsultar);
        await DesignarAsync(conta, p, FuncaoNaBanca.Integrante);

        using HttpResponseMessage resposta = await ConsultarAsync(conta, p.ProcessoId);

        (await LerAsync(resposta)).Should().Be((false, false, true, true, false, false));
    }

    [Fact(DisplayName = "a concessão sem designação, e a designação sem concessão, deixam tudo falso sem erro")]
    public async Task SemDesignacaoOuSemConcessao_TudoFalso()
    {
        Publicado p = await ProcessoLivreAsync();
        string semDesignacao = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(semDesignacao, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.LotesDoRetornoDoInepConsultar);
        string semConcessao = NovaConta();
        await DesignarAsync(semConcessao, p, FuncaoNaBanca.Presidencia);

        using HttpResponseMessage primeira = await ConsultarAsync(semDesignacao, p.ProcessoId);
        using HttpResponseMessage segunda = await ConsultarAsync(semConcessao, p.ProcessoId);

        (await LerAsync(primeira)).Should().Be((false, false, false, false, false, false));
        using JsonDocument corpo = JsonDocument.Parse(await primeira.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("bancasDeHomologacao").GetArrayLength().Should().Be(0);
        (await LerAsync(segunda)).Should().Be((false, false, false, false, false, false));
    }

    [Fact(DisplayName = "o processo que não existe responde 404 e a requisição sem login responde 401")]
    public async Task ProcessoInexistenteESemLogin()
    {
        using HttpResponseMessage inexistente = await ConsultarAsync(NovaConta(), Guid.CreateVersion7());
        using HttpClient anonimo = fixture.Factory.CreateClient();
        using HttpResponseMessage semLogin = await anonimo.GetAsync(new Uri(Rota((await PublicadoAsync()).ProcessoId), UriKind.Relative));

        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        semLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "a consulta não grava registro de acesso: com o registro indisponível ela segue respondendo")]
    public async Task NaoGravaRegistroDeAcesso()
    {
        Publicado p = await ProcessoLivreAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar);
        await DesignarAsync(conta, p, FuncaoNaBanca.Presidencia);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));
        using HttpClient client = semRegistro.CreateClient();

        using HttpResponseMessage resposta = await client.SendAsync(Requisicao(conta, Rota(p.ProcessoId)));

        (await LerAsync(resposta)).Gerar.Should().BeTrue();
    }

    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pode ser usado nesta consulta"));
    }
}
