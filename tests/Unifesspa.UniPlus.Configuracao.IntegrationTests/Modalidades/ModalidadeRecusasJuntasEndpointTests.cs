namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Monolito.Persistencia;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModalidadeRecusasJuntasEndpointTests
{
    private const string Raiz = "/api/configuracao/admin/modalidades";
    private const string Prefixo = "uniplus.configuracao.modalidade.";
    private const string NomeJaExiste = Prefixo + "nome_ja_existe";
    private readonly ConfiguracaoEndpointFixture _fixture;

    public ModalidadeRecusasJuntasEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "PUT reúne as recusas na ordem e preserva a modalidade")]
    public async Task Atualizar_CamposInvalidosENomeRepetido_RetornaRecusasEmOrdem()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = ModalidadeEndpointTests.IdSemeado("AC_I");
        JsonElement antes = await ModalidadeEndpointTests.LerModalidade(client, id);
        JsonElement outra = await ModalidadeEndpointTests.LerModalidade(client, ModalidadeEndpointTests.IdSemeado("AC_Q"));
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Raiz}/{id}",
            new { id, nome = outra.GetProperty("nome").GetString(), descricao = new string('d', 301), baseLegal = new string('b', 501), remanejamento = new { destino = "AC" } });
        await ConferirAsync(resposta, HttpStatusCode.UnprocessableEntity,
            ("descricao", Prefixo + "descricao_tamanho"), ("baseLegal", Prefixo + "base_legal_tamanho"),
            (null, Prefixo + "estrutura_protegida_nao_editavel"), ("nome", NomeJaExiste));
        (await ModalidadeEndpointTests.LerModalidade(client, id)).GetRawText().Should().Be(antes.GetRawText());
    }

    [Fact(DisplayName = "PUT com nome de outra modalidade retorna 409 e preserva a modalidade")]
    public async Task Atualizar_SoNomeRepetido_Retorna409ENaoGrava()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = ModalidadeEndpointTests.IdSemeado("AC_I");
        JsonElement antes = await ModalidadeEndpointTests.LerModalidade(client, id);
        JsonElement outra = await ModalidadeEndpointTests.LerModalidade(client, ModalidadeEndpointTests.IdSemeado("AC_Q"));
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Raiz}/{id}",
            new { id, nome = outra.GetProperty("nome").GetString(), descricao = (string?)null, baseLegal = (string?)null });
        await ConferirAsync(resposta, HttpStatusCode.Conflict, ("nome", NomeJaExiste));
        (await ModalidadeEndpointTests.LerModalidade(client, id)).GetRawText().Should().Be(antes.GetRawText());
    }

    [Fact(DisplayName = "Dois PUT de modalidades diferentes para o mesmo nome novo, ambos já conferidos antes de gravar: um 204, um 409 e uma só modalidade com ele")]
    public async Task Atualizar_MesmoNomeNovoAoMesmoTempo_UmAtualizaEAOutraRecebe409()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        await using PedidosDeAtualizacaoComMesmoNome pedidos = await PedidosDeAtualizacaoComMesmoNome.CriarAsync(client);
        BarreiraDaConsultaDeNomeDeModalidade barreira = new(participantes: 2);
        HttpResponseMessage[] respostas = await EnviarJuntasComBarreiraAsync(barreira, pedidos.Itens);
        barreira.Chegadas.Should().Be(2);
        respostas.Select(static r => (int)r.StatusCode).Order().Should().Equal(204, 409);
        HttpResponseMessage recusada = respostas.Single(static r => r.StatusCode == HttpStatusCode.Conflict);
        await ConferirAsync(recusada, HttpStatusCode.Conflict, ("nome", NomeJaExiste));
        (await ContarModalidadesComNomeAsync(pedidos.Nome)).Should().Be(1);
    }

    private sealed class PedidosDeAtualizacaoComMesmoNome(HttpClient client, Guid idA, Guid idB, JsonElement antesA, JsonElement antesB) : IAsyncDisposable
    {
        public string Nome { get; } = NomeUnico();

        public (HttpMethod Metodo, string Rota, object Corpo)[] Itens =>
        [
            (HttpMethod.Put, $"{Raiz}/{idA}", new { id = idA, nome = Nome, descricao = (string?)null, baseLegal = (string?)null }),
            (HttpMethod.Put, $"{Raiz}/{idB}", new { id = idB, nome = Nome, descricao = (string?)null, baseLegal = (string?)null }),
        ];

        public static async Task<PedidosDeAtualizacaoComMesmoNome> CriarAsync(HttpClient client)
        {
            Guid idA = ModalidadeEndpointTests.IdSemeado("LI_Q");
            Guid idB = ModalidadeEndpointTests.IdSemeado("LI_EP");
            JsonElement antesA = await ModalidadeEndpointTests.LerModalidade(client, idA);
            JsonElement antesB = await ModalidadeEndpointTests.LerModalidade(client, idB);
            return new(client, idA, idB, antesA, antesB);
        }

        public async ValueTask DisposeAsync()
        {
            await ModalidadeEndpointTests.RestaurarAsync(client, idA, antesA);
            await ModalidadeEndpointTests.RestaurarAsync(client, idB, antesB);
        }
    }

    private async Task<HttpResponseMessage[]> EnviarJuntasComBarreiraAsync(
        BarreiraDaConsultaDeNomeDeModalidade barreira, params (HttpMethod Metodo, string Rota, object Corpo)[] pedidos)
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = ServidorComBarreira(barreira);

        // Sobe o servidor antes de armar a barreira, para que a subida não dispute com as requisições.
        using HttpClient subida = servidor.CreateClient();
        barreira.Armar();
        try
        {
            return await Task.WhenAll(pedidos.Select(p => EnviarPeloServidorAsync(servidor, p)));
        }
        finally
        {
            barreira.Desarmar();
        }
    }

    private WebApplicationFactory<HostAssemblyMarker> ServidorComBarreira(BarreiraDaConsultaDeNomeDeModalidade barreira) =>
        _fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(barreira))));

    private static async Task<HttpResponseMessage> EnviarPeloServidorAsync(
        WebApplicationFactory<HostAssemblyMarker> servidor, (HttpMethod Metodo, string Rota, object Corpo) pedido)
    {
        using HttpClient client = servidor.CreateClient();
        return await EnviarAsync(client, pedido.Metodo, pedido.Rota, pedido.Corpo);
    }

    private async Task<int> ContarModalidadesComNomeAsync(string nome)
    {
        using IServiceScope escopo = _fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Modalidades.AsNoTracking().CountAsync(m => m.Nome == nome);
    }

    private static async Task ConferirAsync(
        HttpResponseMessage resposta, HttpStatusCode status, params (string? Campo, string Codigo)[] esperadas)
    {
        resposta.StatusCode.Should().Be(status);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        (string?, string?)[] recebidas = [.. doc.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, e.GetProperty("code").GetString()))];
        recebidas.Should().Equal(esperadas.Select(static e => (e.Campo, (string?)e.Codigo)));
        doc.RootElement.GetProperty("code").GetString().Should().Be(esperadas[0].Codigo);
    }

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, HttpMethod metodo, string rota, object corpo)
    {
        using HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(corpo);
        return await client.SendAsync(request);
    }

    private static string NomeUnico() => $"Modalidade de teste {Guid.NewGuid():N}";
}
