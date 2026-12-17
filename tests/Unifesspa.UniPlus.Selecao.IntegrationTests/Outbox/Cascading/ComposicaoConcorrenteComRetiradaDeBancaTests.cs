namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CenarioDeProcessoComDuasBancas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class ComposicaoConcorrenteComRetiradaDeBancaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Confirmar_ComposicaoAnteriorARetiradaDaBanca_ConcluiEImpedeARetificacao()
    {
        await using CenarioDaComposicaoConcorrenteComARetirada cenario = new(fixture);
        (HttpClient cliente, Guid processo, Guid fase, _, Guid banca, JsonObject vigente, _) =
            await new CenarioDeProcessoComDuasBancas(fixture).PublicarComDuasBancasAsync(nameof(Confirmar_ComposicaoAnteriorARetiradaDaBanca_ConcluiEImpedeARetificacao), cenario.Cliente);
        await cenario.PrepararComposicaoAsync(processo, banca);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        cenario.Retencao.Armar(banca);
        Task<HttpResponseMessage> confirmacao = cenario.ConfirmarAsync(processo, fase, banca);
        int sessaoDaComposicao = await cenario.Retencao.AguardarRetidaAsync();
        Task<HttpResponseMessage> retificacao = EnviarComAConfiguracaoAsync(cliente, processo, documento, SemBancaRetirada(vigente));
        await cenario.AguardarRetificacaoBloqueadaAsync(sessaoDaComposicao, retificacao);
        cenario.Retencao.Liberar();
        using HttpResponseMessage confirmada = await confirmacao;
        using HttpResponseMessage recusada = await retificacao;
        await cenario.ConferirRespostasEEstadoAsync(confirmada, recusada, processo, banca, vigente);
    }
}
