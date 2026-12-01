namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class EnderecoDaInscricaoEndpointTests(CascadingFixture fixture)
{
    private const string Campo = "ENDERECO_RESIDENCIAL";
    private static string Rota(Guid processo) => $"/api/selecao/processos-seletivos/{processo}/inscricao";

    [Fact]
    public async Task Salvar_EnderecoSemBairroELogradouro_GravaORascunho()
    {
        Guid processo = await PublicarAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComGeo("logradouro");
        using HttpClient cliente = host.CreateClient();
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo);
        using HttpResponseMessage resposta = await SalvarAsync(cliente, processo, rascunho, Endereco(null, null));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement salvo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        salvo.GetProperty("formulario").GetProperty("respostas").GetProperty(Campo).GetProperty("cep").GetString().Should().Be("99999000");
    }

    [Fact]
    public async Task Enviar_EnderecoSemNumero_Aceita()
    {
        Guid processo = await PublicarAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComGeo("logradouro");
        using HttpClient cliente = host.CreateClient();
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo);
        using HttpResponseMessage resposta = await EnviarAsync(cliente, processo, rascunho, Endereco("Rua Exemplo", "Bairro Modelo"));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Enviar_CepDeGrandeUsuarioSemBairro_RecusaBairro()
    {
        Guid processo = await PublicarAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComGeo("grande-usuario");
        using HttpClient cliente = host.CreateClient();
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo);
        using HttpResponseMessage resposta = await EnviarAsync(cliente, processo, rascunho, Endereco("Rua Exemplo", null));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("errors").EnumerateArray().Should().Contain(e => e.GetProperty("field").GetString() == Campo + ".bairro"
            && e.GetProperty("code").GetString() == "uniplus.selecao.inscricao.endereco_bairro_obrigatorio");
    }

    private async Task<Guid> PublicarAsync()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient cliente = api.CreateClient();
        (Guid processo, _) = await PublicarAtoAvulsoEndpointTests.PublicarEditalAsync(api, cliente,
            fimDasInscricoes: new DateTimeOffset(2099, 12, 31, 0, 0, 0, TimeSpan.Zero));
        return processo;
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComGeo(string origem) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
                .ComMunicipio("1504208", "PA", "Marabá").ComCep("99999000", "1504208", "PA", origem)));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(
                new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero))));
        }));

    private static object Endereco(string? logradouro, string? bairro) => new
    {
        cep = "99999-000",
        logradouro,
        bairro,
        cidade = new { codigoIbge = "1504208", uf = "PA" },
    };

    private static Task<HttpResponseMessage> SalvarAsync(HttpClient cliente, Guid processo, JsonElement rascunho, object endereco) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Put, Rota(processo),
            "inscricao", new { respostas = new Dictionary<string, object> { [Campo] = endereco } }, rascunho.GetProperty("eTag").GetString(), null);

    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, Guid processo, JsonElement rascunho, object endereco)
    {
        Dictionary<string, object?> respostas = InscricaoPelaBordaDeTeste.RespostasDoEnvio();
        respostas[Campo] = endereco;
        object pedido = new
        {
            ofertaCursoId = rascunho.GetProperty("escolhasDeCurso").GetProperty("ofertas")[0].GetProperty("ofertaCursoOrigemId").GetGuid(),
            respostas,
            grupos = new { },
            aceites = Array.Empty<object>()
        };
        return InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            Rota(processo) + "/envio", "recibo-da-inscricao",
            pedido, rascunho.GetProperty("eTag").GetString(), null);
    }
}
