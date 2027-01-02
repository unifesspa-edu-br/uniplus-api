namespace Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// A trilha da instalação e as tentativas sem pendência pelo host real: a leitura grava o que foi exibido, e a permissão
/// que deixa de valer depois da entrada não entrega dado e grava a recusa das duas permissões (ADR-0153). Isabella
/// Figueiredo administra concessões.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class RegistroDaLeituraDaInstalacaoNoHostTests : InstalacaoTestBase
{
    private const string Administrar = "autorizacao:concessoes:administrar";
    private const string Consultar = "autorizacao:concessoes:consultar";
    private const string Trilha = "/api/autorizacao/instalacoes/{id}/trilha";
    private const string Tentativas = "/api/autorizacao/instalacoes/tentativas-sem-pendencia";
    private const int TamanhoDaPagina = 3;

    public RegistroDaLeituraDaInstalacaoNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "Permissão retirada depois da entrada: a trilha responde 404 e grava as duas recusas")]
    public async Task Trilha_PermissaoRetiradaDepoisDaEntrada_404ComAsDuasRecusas()
    {
        Guid instalacao = await PrepararLeituraAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ObterComoIsabellaAsync(host, RotaCom(Trilha, instalacao));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().NotContain(Numero);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da leitura");
        RegistrosDeIsabella(host).Should().Equal(
            (Administrar, true, "instalacao", null), (Administrar, false, "instalacao", instalacao), (Consultar, false, "instalacao", instalacao));
    }

    [Fact(DisplayName = "Permissão retirada depois da entrada: as tentativas saem vazias e gravam as duas recusas")]
    public async Task Tentativas_PermissaoRetiradaDepoisDaEntrada_VaziasComAsDuasRecusas()
    {
        await PrepararLeituraAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ObterComoIsabellaAsync(host, Tentativas);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument pagina = JsonDocument.Parse(corpo);
        pagina.RootElement.GetArrayLength().Should().Be(0);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da leitura");
        RegistrosDeIsabella(host).Should().Equal(
            (Administrar, true, "instalacao", null), (Administrar, false, "instalacao", null), (Consultar, false, "instalacao", null));
    }

    [Theory(DisplayName = "Com o registro do que foi lido sem gravar, a consulta responde 503 sem entregar o dado")]
    [InlineData(Trilha)]
    [InlineData(Tentativas)]
    public async Task Consulta_RegistroDoItemNaoGravado_503(string rota)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Guid instalacao = await PrepararLeituraAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(static services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroSemOsItens>()));

        using HttpResponseMessage resposta = await ObterComoIsabellaAsync(host, RotaCom(rota, instalacao));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().Contain("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar")
            .And.NotContain(Numero).And.NotContain(Manoel.ContaId.ToString());
    }

    [Fact(DisplayName = "A página cheia das tentativas grava a decisão da borda e um registro por tentativa exibida")]
    public async Task Tentativas_PaginaCheia_UmRegistroPorTentativa()
    {
        await PrepararLeituraAsync();
        using HttpClient isabella = await ClienteQueLeATrilhaAsync();
        RegistroDeDecisoesDeTeste registro = Fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>();
        int antes = registro.Registrados.Count;

        JsonElement pagina = await LerAsync(isabella, $"{Tentativas}?limit={TamanhoDaPagina}");

        Guid[] exibidas = [.. pagina.EnumerateArray().Select(static t => t.GetProperty("id").GetGuid())];
        RegistroDecisaoAcesso[] gravados = [.. registro.Registrados.Skip(antes).Where(static r => r.AtorContaId == Isabella.ContaId.ToString())];
        (exibidas.Length, gravados.Length).Should().Be((TamanhoDaPagina, TamanhoDaPagina + 1), "a decisão da borda e um registro por tentativa");
        gravados.Where(static r => r.ResourceTipo == "tentativa-de-instalacao").Select(static r => r.ResourceId)
            .Should().BeEquivalentTo(exibidas.Select(static id => (Guid?)id));
    }

    // Uma instalação aberta e mais tentativas sem pendência do que cabem numa página, com quem lê já autorizado e com o
    // termo aceito: no host alterado, o aceite consumiria a primeira leitura das concessões.
    private async Task<Guid> PrepararLeituraAsync()
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);
        (Guid instalacao, _) = await IniciarAsync(paulo, Diogo, Isabella);
        await SemearTentativasSemPendenciaAsync(TamanhoDaPagina + 1);
        using HttpClient isabella = await ClienteQueLeATrilhaAsync();
        return instalacao;
    }

    private async Task SemearTentativasSemPendenciaAsync(int quantidade)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        IInstalacaoRepository repositorio = scope.ServiceProvider.GetRequiredService<IInstalacaoRepository>();
        Identidade autor = new(TestAuthHandler.DefaultIssuer, Manoel.ContaId.ToString());
        for (int i = 0; i < quantidade; i++)
        {
            await repositorio.AdicionarTentativaAsync(TentativaDeInstalacao.Registrar(
                null, autor, ResultadoDaTentativaDeInstalacao.CodigoErrado, DateTimeOffset.UtcNow));
        }

        await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
    }

    private WebApplicationFactory<HostAssemblyMarker> ComServicos(Action<IServiceCollection> trocar) =>
        Fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(trocar));

    private static async Task<HttpResponseMessage> ObterComoIsabellaAsync(WebApplicationFactory<HostAssemblyMarker> host, string rota)
    {
        using HttpClient isabella = Autenticar(host.CreateClient(), Isabella, papel: false, email: null, emailVerificado: "true");
        return await isabella.GetAsync(new Uri(rota, UriKind.Relative));
    }

    private static (string Permissao, bool Permitido, string ResourceTipo, Guid? ResourceId)[] RegistrosDeIsabella(
        WebApplicationFactory<HostAssemblyMarker> host) =>
        [.. host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(static r => r.AtorContaId == Isabella.ContaId.ToString())
            .Select(static r => (r.Permissao, r.Permitido, r.ResourceTipo, r.ResourceId))];

    private static string RotaCom(string rota, Guid instalacao) => rota.Replace("{id}", instalacao.ToString(), StringComparison.Ordinal);

    // Aceita a decisão da borda, que não nomeia item, e recusa o registro do que foi lido.
    private sealed class RegistroSemOsItens : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static r => r.ResourceId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("tópico fora"))
                : Task.CompletedTask;
    }
}
