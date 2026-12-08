namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DefinirRegrasPadraoSequenciaCompletaTests(ConfiguracaoEndpointFixture fixture)
    : DadoCandidatoAdminEndpointTestBase(fixture)
{
    [Fact]
    public async Task Definir_DadoDeSistema_AcumulaRecusaDeEstadoAoFinal()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{IdDeCorRaca}/regras-padrao", CorpoCompleto());
        await ConferirAsync(resposta, [.. RecusasDoCorpo(), (null, DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada)]);
    }

    [Fact]
    public async Task Definir_DadoNaoDerivado_AcumulaRecusaDeEstadoAoFinal()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DadoBooleano(CodigoUnico()));
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}/regras-padrao", CorpoComValorInvalido());
        await ConferirAsync(resposta, [("regras[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            (null, DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra)]);
    }

    [Fact]
    public async Task Definir_Derivado_RetornaSequenciaCompleta()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DerivadoCategorico(), "/derivados");
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}/regras-padrao", CorpoCompleto());
        await ConferirAsync(resposta, RecusasDoCorpo());
    }

    [Fact]
    public async Task Definir_DadoAusenteComCorpoCompleto_AcumulaNaoEncontrado()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{Guid.NewGuid()}/regras-padrao", CorpoCompleto());
        await ConferirAsync(resposta, [.. RecusasDoCorpo(), (null, DadoCandidatoErrorCodes.NaoEncontrado)]);
    }

    [Fact]
    public async Task Definir_DadoAusenteComValorInvalido_AcumulaNaoEncontrado()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{Guid.NewGuid()}/regras-padrao", CorpoComValorInvalido());
        await ConferirAsync(resposta, [("regras[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            (null, DadoCandidatoErrorCodes.NaoEncontrado)]);
    }

    [Fact]
    public async Task Definir_DadoAusenteComCorpoValido_RetornaNaoEncontrado()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{Guid.NewGuid()}/regras-padrao", new { regras = Array.Empty<object>() });
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("code").GetString().Should().Be(DadoCandidatoErrorCodes.NaoEncontrado);
        documento.RootElement.TryGetProperty("errors", out _).Should().BeFalse();
    }

    private static object CorpoCompleto() => new
    {
        regras = new object[]
    {
        new { quando = new[] { new object[] { new { dado = "COR_RACA", operador = "INVALIDO", valor = "BRANCA" },
            new { dado = "DATA_NASCIMENTO", operador = "IGUAL", valor = "A" },
            new { dado = "COR_RACA", operador = "IGUAL", valor = "FORA" } } } },
        new { contribui = " ", quando = Array.Empty<object>() },
    }
    };

    private static object CorpoComValorInvalido() => new
    {
        regras = new[]
    {
        new { quando = new[] { new[] { new { dado = "COR_RACA", operador = "IGUAL", valor = "FORA" } } } },
    }
    };

    private static (string?, string)[] RecusasDoCorpo() =>
        [("regras[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
         ("regras[1]", RegraDerivacaoErrorCodes.ContribuiObrigatorio),
         ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel),
         ("regras[0].quando[0][2].valor", PredicadoDnfErrorCodes.ValorForaDoDominio)];

    private static async Task ConferirAsync(HttpResponseMessage resposta, (string?, string)[] esperadas)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, erro.GetProperty("code").GetString()!))
            .Should().Equal(esperadas);
    }
}
