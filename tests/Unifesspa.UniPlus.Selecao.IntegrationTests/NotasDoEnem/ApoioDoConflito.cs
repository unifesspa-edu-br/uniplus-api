namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

internal static class ApoioDoConflito
{
    internal static async Task<(Cenario, Guid)> PrepararConflitoAsync(CascadingFixture fixture, bool comEliminacao = false, bool semSegundaOpcao = false)
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync([0], semSegundaOpcao ? [0] : [], comEliminacao: comEliminacao);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([comEliminacao ? Linha(Pessoas[0], 1, ["100", "100", "100", "100", "100"]) : Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]);
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, arquivo);
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, Rota(cenario));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return (cenario, documento.RootElement.EnumerateArray().Single().GetProperty("ocorrenciaId").GetGuid());
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
