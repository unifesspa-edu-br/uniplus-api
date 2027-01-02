namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Assertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoRecusasTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_PrazoAntecipadoECicloNaoDeclarado_RetornaMesmasRecusasDoEnvioNaOrdem()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(Analisar_PrazoAntecipadoECicloNaoDeclarado_RetornaMesmasRecusasDoEnvioNaOrdem));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(processo.Client, processo.ProcessoId);
        MudarOFimDaPrimeiraFase(documento, -1);
        using HttpRequestMessage pedido = Pedido(processo.ProcessoId, documento, etag);
        using HttpResponseMessage analise = await processo.Client.SendAsync(pedido);
        using HttpResponseMessage envio = await EnviarComAConfiguracaoAsync(processo.Client, processo.ProcessoId, await processo.NovoDocumentoAsync(), documento);
        analise.StatusCode.Should().Be(HttpStatusCode.OK, await analise.Content.ReadAsStringAsync());
        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await envio.Content.ReadAsStringAsync());
        (string? Codigo, string? Campo)[] esperadas = [(TerminoDaInscricaoAntecipado, "/cronograma/fases/0/fim"), (CicloNovoNaoDeclarado, null)];
        (await RecusasAsync(analise)).Should().Equal(esperadas);
        (await RecusasAsync(envio)).Should().Equal(esperadas);
    }

    private static async Task<(string? Codigo, string? Campo)[]> RecusasAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        EnderecoDosErrosDeTeste.ConferirCadaItem(corpo.GetProperty("errors"));
        corpo.GetProperty("errors").EnumerateArray()
            .Where(erro => erro.TryGetProperty("field", out _))
            .Select(erro => erro.GetProperty("field").ValueKind)
            .Should().OnlyContain(tipo => tipo == JsonValueKind.String);
        return [.. corpo.GetProperty("errors").EnumerateArray().Select(erro =>
            (erro.GetProperty("code").GetString(), erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null))];
    }
}
