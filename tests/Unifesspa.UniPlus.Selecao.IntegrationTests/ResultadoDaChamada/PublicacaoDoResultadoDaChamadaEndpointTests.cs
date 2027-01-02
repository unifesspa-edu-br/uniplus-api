namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>A rota que publica o resultado preliminar de uma chamada com a lista assinada.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicacaoDoResultadoDaChamadaEndpointTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        _host = await CriarAsync(fixture);
        _publicacao = new(fixture, _host, api.Sobre(fixture));
        await TiposDeAtoSeeder.SemearTiposAsync(
            fixture.Factory.Services, [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Fact(DisplayName = "Com a lista assinada, a rota responde 201 com o endereço do ato, e o pedido repetido devolve a mesma resposta")]
    public async Task Post_ListaAssinada_CriaUmSoAto()
    {
        (Guid chamada, object corpo) = await PrepararAsync();
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await PublicarAsync(chamada, corpo, chave);
        using HttpResponseMessage repetida = await PublicarAsync(chamada, corpo, chave);

        string texto = await primeira.Content.ReadAsStringAsync();
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, texto);
        primeira.Headers.Location.Should().NotBeNull();
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        (await repetida.Content.ReadAsStringAsync()).Should().Be(texto);
        (await PrazosAsync()).Should().Be(1);
    }

    [Fact(DisplayName = "Um novo pedido para a chamada já publicada responde 422, sem outro prazo")]
    public async Task Post_ChamadaJaPublicada_Recusa()
    {
        (Guid chamada, object corpo) = await PrepararAsync();
        using HttpResponseMessage primeira = await PublicarAsync(chamada, corpo);

        using HttpResponseMessage segunda = await PublicarAsync(chamada, corpo);

        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await segunda.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.ato_do_processo.produto_ja_publicado");
        (await PrazosAsync()).Should().Be(1);
    }

    [Fact(DisplayName = "Quem só publica na unidade dona do processo recebe 404, e nada é gravado")]
    public async Task Post_SemPermissaoNaFase_NaoEncontrado()
    {
        (Guid chamada, object corpo) = await PrepararAsync();

        using HttpResponseMessage resposta = await PublicarAsync(chamada, corpo, conta: PublicaSoNaDona);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await RecusaAsync(resposta)).Codigo.Should().Be(NaoEncontrado);
        (await PrazosAsync()).Should().Be(0);
    }

    private async Task<(Guid Chamada, object Corpo)> PrepararAsync()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        ListaDaChamadaAssinada lista = await _publicacao.Listas.ProntaAsync(convocados.Chamada.Id);
        return (convocados.Chamada.Id, new
        {
            dataDoAto = new DateOnly(2026, 2, 11),
            documentoPrincipalId = await _publicacao.DocumentoAsync(),
            documentoDoResultadoId = lista.DocumentoId,
            arquivosAssinados = lista.Assinados,
            numero = "5/2026",
            politicaDeDivulgacaoConfirmada = true,
        });
    }

    private async Task<HttpResponseMessage> PublicarAsync(Guid chamadaId, object corpo, string? chave = null, string conta = PublicaNoCga)
    {
        using HttpClient cliente = _publicacao.CriarCliente();
        string rota = $"/api/selecao/processos-seletivos/{_host.Processo.Id}/produtos-previstos/{_host.Preliminar.Id}/chamadas/{chamadaId}/publicacoes";
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative)) { Content = JsonContent.Create(corpo) };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private Task<int> PrazosAsync() => _host.NoBancoAsync(db => db.PrazosDeRecurso.CountAsync(p => p.ProcessoSeletivoId == _host.Processo.Id));
}
