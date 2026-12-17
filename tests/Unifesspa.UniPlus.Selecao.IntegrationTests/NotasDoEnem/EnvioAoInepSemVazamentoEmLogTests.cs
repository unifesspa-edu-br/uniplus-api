namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class EnvioAoInepSemVazamentoEmLogTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Gerar_InscritosDaEdicao_NaoRegistraCpfEmLog()
    {
        Publicado processo = await SemearEPublicarAsync(fixture);
        await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, processo, [0, 1], semSegundaOpcao: []);
        LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = fixture.Factory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        using HttpClient client = servidor.CreateClient();
        using HttpRequestMessage pedido = CriarPedido(processo);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        string mensagens = string.Join('\n', logs.Mensagens);
        mensagens.Should().Contain("Envio ao INEP");
        ConferirSemCpf(mensagens);
    }

    [Fact]
    public async Task Baixar_ParteComInscritos_NaoRegistraCpfEmLog()
    {
        Publicado processo = await SemearEPublicarAsync(fixture);
        await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, processo, [0, 1], semSegundaOpcao: []);
        string envio = await GerarEnvioAsync(processo);
        LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = fixture.Factory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        using HttpClient client = servidor.CreateClient();
        using HttpRequestMessage pedido = CriarPedidoDeDownload(processo, envio);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        conteudo.Should().Contain(PersonasDeTeste.Candidatas[0].Cpf).And.Contain(PersonasDeTeste.Candidatas[1].Cpf);
        ConferirSemCpf(string.Join('\n', logs.Mensagens));
    }

    private async Task<string> GerarEnvioAsync(Publicado processo)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = CriarPedido(processo);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.GetProperty("id").GetString()!;
    }

    private static HttpRequestMessage CriarPedidoDeDownload(Publicado processo, string envio)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo.ProcessoId}/etapas/{processo.EtapaDoEnemId}/edicoes-do-enem/{Edicao}/envios-ao-inep/{envio}/partes/1/arquivo";
        HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return pedido;
    }

    private static void ConferirSemCpf(string mensagens)
    {
        foreach (PersonasDeTeste.PessoaFicticia pessoa in PersonasDeTeste.Candidatas.Take(2))
        {
            mensagens.Should().NotContain(pessoa.Cpf);
        }
    }

    private static HttpRequestMessage CriarPedido(Publicado processo)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo.ProcessoId}/etapas/{processo.EtapaDoEnemId}/edicoes-do-enem/{Edicao}/envios-ao-inep";
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative))
        { Content = JsonContent.Create(new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" }) };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return pedido;
    }
}
