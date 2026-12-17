namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

[Collection(CascadingCollection.Name)]
public sealed class ComposicaoNaBancaRetiradaDuranteRetificacaoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Incluir_RetificacaoAnteriorRetiraABanca_EsperaERecusa()
    {
        await using CenarioDaRetificacaoConcorrenteComAComposicao cenario = new(fixture);
        (_, Guid processo, Guid fase, _, Guid banca, JsonObject vigente, _) = await new CenarioDeProcessoComDuasBancas(fixture)
            .PublicarComDuasBancasAsync(nameof(Incluir_RetificacaoAnteriorRetiraABanca_EsperaERecusa), cenario.Cliente);
        (Task<HttpResponseMessage> retificacao, int sessao) = await cenario.ReterRetificacaoAsync(processo, vigente);
        Task<HttpResponseMessage> inclusao = cenario.IncluirAsync(processo, fase, banca);
        await cenario.AguardarComposicaoBloqueadaAsync(sessao);
        cenario.Retencao.Liberar();
        using HttpResponseMessage concluida = await retificacao;
        concluida.StatusCode.Should().Be(HttpStatusCode.NoContent, await concluida.Content.ReadAsStringAsync());
        using HttpResponseMessage recusada = await inclusao;
        string corpo = await recusada.Content.ReadAsStringAsync();
        recusada.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().Contain("uniplus.selecao.banca.nao_encontrada");
        await cenario.ConferirRetiradaAsync(processo, banca);
    }
}
