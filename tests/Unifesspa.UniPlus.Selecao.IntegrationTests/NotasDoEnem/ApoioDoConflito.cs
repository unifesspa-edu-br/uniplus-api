namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

internal static class ApoioDoConflito
{
    /// <param name="comEliminacao">O edital elimina quem tira menos de 400 na Redação, e a primeira linha tira 100.</param>
    /// <param name="notaDaSegundaLinha">A nota da segunda linha em todas as áreas.</param>
    internal static async Task<(Cenario, Guid)> PrepararConflitoAsync(
        CascadingFixture fixture, bool comEliminacao = false, bool semSegundaOpcao = false, string notaDaSegundaLinha = "700")
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync([0], semSegundaOpcao ? [0] : [], comEliminacao: comEliminacao);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([comEliminacao ? Linha(Pessoas[0], 1, ["100", "100", "100", "100", "100"]) : Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, [.. Enumerable.Repeat(notaDaSegundaLinha, 5)])]);
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, arquivo);
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
        return (cenario, await OcorrenciaAsync(cliente, cenario));
    }

    /// <summary>A única ocorrência de linhas em conflito do retorno importado.</summary>
    internal static async Task<Guid> OcorrenciaAsync(HttpClient cliente, Cenario cenario)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, Rota(cenario));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return documento.RootElement.EnumerateArray().Single().GetProperty("ocorrenciaId").GetGuid();
    }

    /// <summary>Decide pela linha dada o conflito no curso dado.</summary>
    internal static async Task<HttpResponseMessage> DecidirAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, Guid curso, string justificativa, int linha = 1)
    {
        string rota = $"{Rota(cenario)}/{ocorrencia}/cursos/{curso}/decisoes";
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, rota, JsonContent.Create(new { numeroDaLinha = linha, justificativa }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
