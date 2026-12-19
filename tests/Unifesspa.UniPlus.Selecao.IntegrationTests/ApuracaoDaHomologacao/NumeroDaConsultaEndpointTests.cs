namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class NumeroDaConsultaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_NumeroComPermissao_RetornaInscricaoETotalFiltrado()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(2);
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId);
        string numero = $"UNI-{ids[0].ToString("N")[^16..]}";
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(Rota(cenario, numero), pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        json.RootElement.EnumerateArray().Select(item => item.GetProperty("inscricaoId").GetGuid()).Should().Equal(ids[0]);
        resposta.Headers.GetValues("X-Total-Count").Should().ContainSingle().Which.Should().Be("1");
    }

    private static string Rota(CenarioDaConsultaComPostgres cenario, string numero) =>
        $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/fases/{cenario.Ato.Fase.FaseId}/bancas/{cenario.Ato.Vinculos.BancaId}/apuracao-da-homologacao?numeroDaInscricao={numero}&include_total=true";
}
