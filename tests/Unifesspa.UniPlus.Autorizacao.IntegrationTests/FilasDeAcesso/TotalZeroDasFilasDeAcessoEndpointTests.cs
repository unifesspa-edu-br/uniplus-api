namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.FilasDeAcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Paginacao;

/// <summary>Comprova o total zero em um banco efêmero sem pedidos ou providências pendentes.</summary>
[Collection(AutorizacaoTotaisVaziasEndpointCollection.Name)]
public sealed class TotalZeroDasFilasDeAcessoEndpointTests
{
    private const string RotaDosTotais = "/api/autorizacao/filas-de-acesso/totais";
    private readonly ApoioDosCursoresDeAutorizacao _apoio;

    public TotalZeroDasFilasDeAcessoEndpointTests(AutorizacaoEndpointFixture fixture) =>
        _apoio = new ApoioDosCursoresDeAutorizacao(fixture);

    [Fact(DisplayName = "Fila acessível sem pendências retorna zero no endpoint")]
    public async Task Totais_FilaAcessivelSemPendencias_RetornaZero()
    {
        using HttpClient gestor = await _apoio.ClienteDeGovernancaAsync("totais.zero", TipoDeGovernanca.GestorDeAcessos);

        using HttpResponseMessage resposta = await gestor.GetAsync(new Uri(RotaDosTotais, UriKind.Relative));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument totais = JsonDocument.Parse(corpo);

        totais.RootElement.GetProperty("gestaoDeAcessos").GetInt64().Should().Be(0);
        totais.RootElement.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
        totais.RootElement.GetProperty("providencias").GetInt64().Should().Be(0);

        await ConferirZeroDoRepresentanteAsync();
    }

    private async Task ConferirZeroDoRepresentanteAsync()
    {
        using HttpClient representante = await _apoio.ClienteDeGovernancaAsync("totais.zero.representante", TipoDeGovernanca.RepresentanteDoControlador);
        using HttpResponseMessage respostaDoRepresentante = await representante.GetAsync(new Uri(RotaDosTotais, UriKind.Relative));
        string corpoDoRepresentante = await respostaDoRepresentante.Content.ReadAsStringAsync();
        respostaDoRepresentante.StatusCode.Should().Be(HttpStatusCode.OK, corpoDoRepresentante);
        using JsonDocument totaisDoRepresentante = JsonDocument.Parse(corpoDoRepresentante);
        totaisDoRepresentante.RootElement.GetProperty("representanteDoControlador").GetInt64().Should().Be(0);
    }
}
