namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Providencias;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;

[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class EmailNoAtendimentoEndpointTests(AutorizacaoEndpointFixture fixture) : ProvidenciaEndpointTestBase(fixture)
{
    [Fact]
    public async Task Atender_ComEmailLidoNaConcessao_RevogaEAtende()
    {
        (Guid concessao, Guid providencia) = await ProvidenciaAbertaAsync();
        using HttpClient cliente = await ClienteDoGestorAsync(Diogo);
        using JsonDocument detalhe = await LerAsync(cliente, $"{Rota}/{concessao}");
        string? email = detalhe.RootElement.GetProperty("emailDoBeneficiario").GetString();
        using HttpResponseMessage resposta = await AtenderAsync(cliente, providencia, email);
        JsonElement corpo = await CorpoAsync(resposta, HttpStatusCode.OK);
        corpo.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("ATENDIDA");
        corpo.GetProperty("concessao").GetProperty("ativa").GetBoolean().Should().BeFalse();
    }
}
