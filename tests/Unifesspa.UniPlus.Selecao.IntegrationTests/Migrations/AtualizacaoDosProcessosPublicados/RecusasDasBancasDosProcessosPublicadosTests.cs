namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection("Atualizacao dos processos publicados")]
public sealed class RecusasDasBancasDosProcessosPublicadosTests : IAsyncLifetime, IDisposable
{
    private static readonly string[] CodigosDasRecusasNovas =
    [
        "uniplus.selecao.banca.votacao_nao_se_aplica",
        "uniplus.selecao.banca.forma_de_atribuicao_obrigatoria",
        "uniplus.selecao.banca.criterio_de_atribuicao_do_recurso_nao_se_aplica",
        "uniplus.selecao.banca.redesignacao_de_recurso_nao_se_aplica",
    ];

    private readonly ApoioDaAtualizacaoDosProcessos _apoio = new();

    public Task InitializeAsync() => _apoio.InitializeAsync();
    public Task DisposeAsync() => _apoio.DisposeAsync();
    public void Dispose() => _apoio.Dispose();

    [Fact]
    public async Task Analisar_ProcessosPublicados_NaoApresentaRecusasNovasDasBancas()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await _apoio.PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        processos.Should().HaveCount(2);
        foreach (string processo in processos) await ConferirRecusasNovasAsync(cliente, Guid.Parse(processo));
    }

    private static async Task ConferirRecusasNovasAsync(HttpClient cliente, Guid processo)
    {
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, documento, etag);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.analise-da-retificacao.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString())
            .Should().NotContain(CodigosDasRecusasNovas);
    }
}
