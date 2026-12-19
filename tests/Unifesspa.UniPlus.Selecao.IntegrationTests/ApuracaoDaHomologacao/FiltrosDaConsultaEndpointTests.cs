namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class FiltrosDaConsultaEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("sugestao=todas", "filtro_de_sugestao_invalido")]
    [InlineData("situacaoDoParecer=xyz", "filtro_de_situacao_do_parecer_invalido")]
    public async Task Consultar_FiltroComCodigoNaoPublicado_RetornaErro400(string filtro, string sufixo)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(filtro);
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.apuracao_da_homologacao." + sufixo);
    }

    [Fact]
    public async Task Consultar_SugestaoComCodigoPublicado_RetornaSucesso()
    {
        using HttpResponseMessage resposta = await ConsultarAsync("sugestao=DEFERIR");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<HttpResponseMessage> ConsultarAsync(string filtro)
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId);
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/fases/{cenario.Ato.Fase.FaseId}/bancas/{cenario.Ato.Vinculos.BancaId}/apuracao-da-homologacao?{filtro}";
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(rota, pessoa);
        return await cliente.SendAsync(pedido);
    }
}
