namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.RegistrosDeAcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Concessoes;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// A permissão que deixa de valer entre a entrada e a leitura: a consulta de concessões não entrega dado e grava a
/// recusa das duas permissões que dariam a leitura (ADR-0153). Diogo Souza administra concessões.
/// </summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class RecusaNaLeituraDasConcessoesTests : ConcessaoEndpointTestBase, IAsyncLifetime
{
    private const string Consultar = "autorizacao:concessoes:consultar";

    public RecusaNaLeituraDasConcessoesTests(AutorizacaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // O banco é compartilhado com as outras classes: o que o teste deu ao beneficiário sai depois de cada um.
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(Fixture.Factory.Services, Leandro.ContaId);

    [Theory(DisplayName = "Permissão retirada depois da entrada: o detalhe e a trilha respondem 404 e gravam as duas recusas")]
    [InlineData("/api/autorizacao/concessoes/{id}")]
    [InlineData("/api/autorizacao/concessoes/{id}/trilha")]
    public async Task Obter_PermissaoRetiradaDepoisDaEntrada_404ComAsDuasRecusas(string rota)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Guid concessao = await ConcessaoALerAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ObterComoDiogoAsync(host, rota.Replace("{id}", concessao.ToString(), StringComparison.Ordinal));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().NotContain(EmailDoBeneficiario).And.NotContain("CONCEDIDA");
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da leitura");
        RecusaNaLeituraDeTeste.Registros(host, Diogo.ContaId).Should().Equal(
            (Administrar, true, null), (Administrar, false, concessao), (Consultar, false, concessao));
    }

    [Fact(DisplayName = "Permissão retirada depois da entrada: a lista sai vazia e grava as duas recusas")]
    public async Task Listar_PermissaoRetiradaDepoisDaEntrada_VaziaComAsDuasRecusas()
    {
        await ConcessaoALerAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ObterComoDiogoAsync(host, Rota);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument pagina = JsonDocument.Parse(corpo);
        JsonElement itens = pagina.RootElement.ValueKind == JsonValueKind.Array ? pagina.RootElement : pagina.RootElement.GetProperty("items");
        itens.GetArrayLength().Should().Be(0);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da leitura");
        RecusaNaLeituraDeTeste.Registros(host, Diogo.ContaId).Should().Equal(
            (Administrar, true, null), (Administrar, false, null), (Consultar, false, null));
    }

    [Theory(DisplayName = "Com a recusa da leitura sem gravar, a consulta de concessões responde 503")]
    [InlineData("/api/autorizacao/concessoes")]
    [InlineData("/api/autorizacao/concessoes/{id}")]
    [InlineData("/api/autorizacao/concessoes/{id}/trilha")]
    public async Task Consulta_RecusaNaoGravada_503(string rota)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Guid concessao = await ConcessaoALerAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(
            services => leituras = RecusaNaLeituraDeTeste.RetirarConcessoesSemGravarAsRecusas(services));

        using HttpResponseMessage resposta = await ObterComoDiogoAsync(host, rota.Replace("{id}", concessao.ToString(), StringComparison.Ordinal));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().Contain("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar").And.NotContain(EmailDoBeneficiario);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a falha é da recusa da leitura");
    }

    private async Task<Guid> ConcessaoALerAsync()
    {
        await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Diogo.ContaId, TipoDeGovernanca.GestorDeAcessos);
        return await ConcederAsync(await CriarPerfilComumAsync(), Leandro, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
    }

    private WebApplicationFactory<HostAssemblyMarker> ComServicos(Action<IServiceCollection> trocar) =>
        Fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(trocar));

    private static async Task<HttpResponseMessage> ObterComoDiogoAsync(WebApplicationFactory<HostAssemblyMarker> host, string rota)
    {
        using HttpClient diogo = ClienteEm(host, Diogo);
        return await diogo.GetAsync(new Uri(rota, UriKind.Relative));
    }
}
