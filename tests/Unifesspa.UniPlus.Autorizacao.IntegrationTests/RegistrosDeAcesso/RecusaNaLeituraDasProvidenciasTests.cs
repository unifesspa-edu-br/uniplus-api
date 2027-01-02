namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.RegistrosDeAcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Providencias;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// A permissão que deixa de valer entre a entrada e a leitura: a consulta de providências não entrega dado e grava a
/// recusa das duas permissões que dariam a leitura (ADR-0153). Diogo Souza administra concessões.
/// </summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class RecusaNaLeituraDasProvidenciasTests : ProvidenciaEndpointTestBase, IAsyncLifetime
{
    private const string Solicitar = "autorizacao:providencias:solicitar";

    public RecusaNaLeituraDasProvidenciasTests(AutorizacaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // O banco é compartilhado com as outras classes: o que o teste deu ao beneficiário sai depois de cada um.
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(Fixture.Factory.Services, Leandro.ContaId);

    [Fact(DisplayName = "Permissão retirada depois da entrada: o detalhe responde 403 e grava as duas recusas")]
    public async Task Obter_PermissaoRetiradaDepoisDaEntrada_403ComAsDuasRecusas()
    {
        Guid providencia = await ProvidenciaALerAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ObterComoDiogoAsync(host, $"{RotaDasProvidencias}/{providencia}");

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, corpo);
        corpo.Should().NotContain(Fundamento);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da leitura");
        RecusaNaLeituraDeTeste.Registros(host, Diogo.ContaId).Should().Equal(
            (Administrar, true, null), (Administrar, false, providencia), (Solicitar, false, providencia));
    }

    [Fact(DisplayName = "Permissão retirada depois da entrada: a fila sai vazia e grava as duas recusas")]
    public async Task Listar_PermissaoRetiradaDepoisDaEntrada_VaziaComAsDuasRecusas()
    {
        await ProvidenciaALerAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ObterComoDiogoAsync(host, RotaDasProvidencias);

        JsonElement pagina = await CorpoAsync(resposta, HttpStatusCode.OK);
        JsonElement itens = pagina.ValueKind == JsonValueKind.Array ? pagina : pagina.GetProperty("items");
        itens.GetArrayLength().Should().Be(0);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da leitura");
        RecusaNaLeituraDeTeste.Registros(host, Diogo.ContaId).Should().Equal(
            (Administrar, true, null), (Administrar, false, null), (Solicitar, false, null));
    }

    [Theory(DisplayName = "Com a recusa da leitura sem gravar, a consulta de providências responde 503")]
    [InlineData("/api/autorizacao/providencias")]
    [InlineData("/api/autorizacao/providencias/{id}")]
    public async Task Consulta_RecusaNaoGravada_503(string rota)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Guid providencia = await ProvidenciaALerAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(
            services => leituras = RecusaNaLeituraDeTeste.RetirarConcessoesSemGravarAsRecusas(services));

        using HttpResponseMessage resposta = await ObterComoDiogoAsync(host, rota.Replace("{id}", providencia.ToString(), StringComparison.Ordinal));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().Contain("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar").And.NotContain(Fundamento);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a falha é da recusa da leitura");
    }

    private async Task<Guid> ProvidenciaALerAsync()
    {
        (Guid _, Guid providencia) = await ProvidenciaAbertaAsync();
        await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Diogo.ContaId, TipoDeGovernanca.GestorDeAcessos);
        return providencia;
    }

    private WebApplicationFactory<HostAssemblyMarker> ComServicos(Action<IServiceCollection> trocar) =>
        Fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(trocar));

    private static async Task<HttpResponseMessage> ObterComoDiogoAsync(WebApplicationFactory<HostAssemblyMarker> host, string rota)
    {
        using HttpClient diogo = ClienteEm(host, Diogo);
        return await diogo.GetAsync(new Uri(rota, UriKind.Relative));
    }
}
