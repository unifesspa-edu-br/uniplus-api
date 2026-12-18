namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.CalendariosDiasUteis;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class CoberturaDoCalendarioEndpointTests
{
    private const string AdminPath = "/api/configuracao/admin/calendarios-dias-uteis";
    private const string ColecaoPath = "/api/configuracao/calendarios-dias-uteis";
    private readonly ConfiguracaoEndpointFixture _fixture;

    public CoberturaDoCalendarioEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Criar_CoberturaAusente_AcumulaCamposObrigatorios()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await Enviar(client, new { versaoDoCalendario = Versao(), diasNaoUteis = new[] { Dia("2026-04-21") } });
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] erros = documento.RootElement.GetProperty("errors").EnumerateArray().ToArray();
        erros.Select(erro => erro.GetProperty("field").GetString()).Should().BeEquivalentTo("inicioDaCobertura", "fimDaCobertura");
        erros.Should().OnlyContain(erro => erro.GetProperty("code").GetString() == "uniplus.validacao.obrigatorio");
    }

    [Fact]
    public async Task Criar_CoberturaInvertida_RecusaFim()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await Enviar(client, new { versaoDoCalendario = Versao(), inicioDaCobertura = "2026-12-31", fimDaCobertura = "2026-01-01", diasNaoUteis = new[] { Dia("2026-04-21") } });
        await ConferirErro(resposta, "fimDaCobertura", "cobertura_invertida");
    }

    [Theory]
    [InlineData("2025-12-31")]
    [InlineData("2027-01-01")]
    public async Task Criar_DiaForaDaCobertura_RecusaData(string data)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await Enviar(client, new { versaoDoCalendario = Versao(), inicioDaCobertura = "2026-01-01", fimDaCobertura = "2026-12-31", diasNaoUteis = new[] { Dia(data) } });
        await ConferirErro(resposta, "diasNaoUteis[0].data", "dia_fora_da_cobertura");
    }

    [Fact]
    public async Task Consultar_CoberturaDeclarada_RetornaDatasNaListaENoDetalhe()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await Enviar(client, new { versaoDoCalendario = Versao(), inicioDaCobertura = "2026-01-01", fimDaCobertura = "2026-12-31", diasNaoUteis = new[] { Dia("2026-04-21") } });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await resposta.Content.ReadFromJsonAsync<Guid>();
        using JsonDocument detalhe = JsonDocument.Parse(await client.GetStringAsync(new Uri($"{ColecaoPath}/{id}", UriKind.Relative)));
        using JsonDocument lista = JsonDocument.Parse(await client.GetStringAsync(new Uri(ColecaoPath, UriKind.Relative)));
        ConferirDatas(detalhe.RootElement);
        ConferirDatas(lista.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id));
    }

    [Fact]
    public async Task ConsultarEAlterar_CalendarioAntigo_DevolveDatasNulasERecusaAlteracoes()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage criar = await Enviar(client, new { versaoDoCalendario = Versao(), inicioDaCobertura = "2026-01-01", fimDaCobertura = "2026-12-31", diasNaoUteis = new[] { Dia("2026-04-21") } });
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criar.Content.ReadFromJsonAsync<Guid>();
        await RemoverCobertura(id);
        using JsonDocument detalhe = JsonDocument.Parse(await client.GetStringAsync(new Uri($"{ColecaoPath}/{id}", UriKind.Relative)));
        using JsonDocument lista = JsonDocument.Parse(await client.GetStringAsync(new Uri(ColecaoPath, UriKind.Relative)));
        ConferirDatasNulas(detalhe.RootElement);
        ConferirDatasNulas(lista.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id));
        using HttpResponseMessage vigente = await Enviar(client, null, $"{AdminPath}/{id}/vigente");
        using HttpResponseMessage incluir = await Enviar(client, Dia("2026-05-01"), $"{AdminPath}/{id}/dias-nao-uteis");
        await ConferirCodigo(vigente, "cobertura_nao_declarada");
        await ConferirCodigo(incluir, "cobertura_nao_declarada");
    }

    private async Task RemoverCobertura(Guid id)
    {
        await using NpgsqlConnection conexao = new(_fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("UPDATE configuracao.calendarios_de_dias_uteis SET inicio_da_cobertura = NULL, fim_da_cobertura = NULL WHERE id = @id", conexao);
        comando.Parameters.AddWithValue("id", id);
        (await comando.ExecuteNonQueryAsync()).Should().Be(1);
    }

    private static void ConferirDatasNulas(JsonElement item)
    {
        item.GetProperty("inicioDaCobertura").ValueKind.Should().Be(JsonValueKind.Null);
        item.GetProperty("fimDaCobertura").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task ConferirCodigo(HttpResponseMessage resposta, string sufixo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("code").GetString().Should().Be($"uniplus.configuracao.calendario_dias_uteis.{sufixo}");
    }

    private static void ConferirDatas(JsonElement item)
    {
        item.GetProperty("inicioDaCobertura").GetString().Should().Be("2026-01-01");
        item.GetProperty("fimDaCobertura").GetString().Should().Be("2026-12-31");
    }

    private static async Task ConferirErro(HttpResponseMessage resposta, string campo, string sufixo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro => erro.GetProperty("field").GetString() == campo && erro.GetProperty("code").GetString() == $"uniplus.configuracao.calendario_dias_uteis.{sufixo}");
    }

    private static string Versao() => $"cal-{Guid.NewGuid():N}"[..20];
    private static object Dia(string data) => new { abrangencia = "NACIONAL", data, descricao = "Feriado" };

    private static async Task<HttpResponseMessage> Enviar(HttpClient client, object? corpo, string path = AdminPath)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(path, UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(corpo);
        return await client.SendAsync(request);
    }
}
