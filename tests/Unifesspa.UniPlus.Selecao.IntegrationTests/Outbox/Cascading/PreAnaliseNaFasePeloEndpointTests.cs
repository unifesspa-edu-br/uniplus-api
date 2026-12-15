namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;

[Collection(CascadingCollection.Name)]
public sealed class PreAnaliseNaFasePeloEndpointTests(CascadingFixture ambiente)
{
    private static JsonObject Fase(ProcessoEmRascunhoParaOCronograma processo, string? chave)
    {
        JsonObject fase = processo.Fase("ENSALAMENTO", 1);
        fase["etapaDePreAnaliseChave"] = chave;
        return fase;
    }

    private async Task<string?> LerAsync(ProcessoEmRascunhoParaOCronograma processo)
    {
        using HttpClient cliente = ambiente.Factory.CreateClient();
        return (await LerProcessoPelaApiAsync(cliente, processo.ProcessoId)).CronogramaFases.Single().EtapaDePreAnaliseChave;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("conferencia_1")]
    public async Task PutEGet_ChaveOpcional_VoltaDoBanco(string? chave)
    {
        ProcessoEmRascunhoParaOCronograma processo = await ProcessoEmRascunhoParaOCronograma.PrepararAsync(ambiente, "ENSALAMENTO");
        using HttpResponseMessage resposta = await processo.GravarAsync(Fase(processo, chave));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await LerAsync(processo)).Should().Be(chave);
    }

    [Fact]
    public async Task PutIntegral_ConservaTrocaEOmiteAChave()
    {
        ProcessoEmRascunhoParaOCronograma processo = await ProcessoEmRascunhoParaOCronograma.PrepararAsync(ambiente, "ENSALAMENTO");
        await GravarConferindoAsync(processo, "conferencia_1");
        await GravarConferindoAsync(processo, await LerAsync(processo));
        await GravarConferindoAsync(processo, "conferencia_2");
        using HttpResponseMessage resposta = await processo.GravarAsync(processo.Fase("ENSALAMENTO", 1));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await LerAsync(processo)).Should().BeNull();
    }

    private async Task GravarConferindoAsync(ProcessoEmRascunhoParaOCronograma processo, string? chave)
    {
        using HttpResponseMessage resposta = await processo.GravarAsync(Fase(processo, chave));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await LerAsync(processo)).Should().Be(chave);
    }

    [Fact]
    public async Task Put_ChaveInvalida_RecusaCampoECodigo()
    {
        ProcessoEmRascunhoParaOCronograma processo = await ProcessoEmRascunhoParaOCronograma.PrepararAsync(ambiente, "ENSALAMENTO");
        using HttpResponseMessage resposta = await processo.GravarAsync(Fase(processo, "Invalida"));
        ErroDaRecusa erro = (await ErrosDaRecusaAsync(resposta)).Should().ContainSingle().Which;
        (erro.Campo, erro.Codigo).Should().Be(("fases[0].etapaDePreAnaliseChave", "uniplus.selecao.chave_local.invalida"));
    }
}
