namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O pedido de salvar o rascunho e o de enviar a inscrição pelo HTTP: o aceite de termo sem o id da versão, com a chave
/// omitida ou nula, é recusado com 422 como campo obrigatório no caminho do aceite, junto das demais recusas do corpo, e a
/// inscrição não muda.
/// </summary>
[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class AceiteSemVersaoNoCorpoDaInscricaoEndpointTests
{
    private const string Dono = "sub-aceite-sem-versao-da-inscricao";
    private const string AceiteSemChave = """{ "formularioCodigo": "INSCRICAO", "codigo": "DECLARACAO_VERACIDADE", "hashVersao": "hash" }""";
    private const string AceiteComChaveNula = """{ "formularioCodigo": "INSCRICAO", "codigo": "DECLARACAO_VERACIDADE", "versaoId": null, "hashVersao": "hash" }""";
    private const string AceiteSemChaveNemCodigo = """{ "formularioCodigo": "INSCRICAO", "hashVersao": "hash" }""";

    private readonly InstantesEmResiduoFixture _fixture;

    public AceiteSemVersaoNoCorpoDaInscricaoEndpointTests(InstantesEmResiduoFixture fixture) => _fixture = fixture;

    private InstantesEmResiduoApiFactory Fabrica => _fixture.Factory;

    [Theory(DisplayName = "Aceite sem o id da versão, com a chave omitida ou nula, é recusado com 422 em aceites[0].versaoId, ao salvar e ao enviar, e a inscrição não muda")]
    [InlineData(false, AceiteSemChave)]
    [InlineData(false, AceiteComChaveNula)]
    [InlineData(true, AceiteSemChave)]
    [InlineData(true, AceiteComChaveNula)]
    public async Task AceiteSemVersao_422_NoCampoDoAceiteEInscricaoIntacta(bool enviar, string aceite)
    {
        Guid processoId = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);

        using HttpResponseMessage resposta = await SalvarOuEnviarAsync(processoId, enviar, etagAntes, $$"""{ "aceites": [ {{aceite}} ] }""");

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "aceites[0].versaoId");
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    [Theory(DisplayName = "Aceite sem o id da versão junto de grupo malformado e de aceite sem código acumula as recusas na mesma resposta, e a inscrição não muda")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AceiteSemVersaoComOutrasRecusas_422_AcumulaEInscricaoIntacta(bool enviar)
    {
        Guid processoId = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);
        string corpo = $$"""{ "grupos": { "COMPOSICAO_FAMILIAR": null }, "aceites": [ {{AceiteSemChaveNemCodigo}} ] }""";

        using HttpResponseMessage resposta = await SalvarOuEnviarAsync(processoId, enviar, etagAntes, corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("COMPOSICAO_FAMILIAR", "uniplus.selecao.inscricao.grupo_mal_formado"),
            ("aceites[0].codigo", "uniplus.selecao.inscricao.aceite_mal_formado"),
            ("aceites[0].versaoId", RecusaDeCampoObrigatorioNoDominio.Code));
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    private async Task<Guid> PrepararInscricaoAsync()
    {
        (Guid processoId, _) = await ProcessoPublicadoComExigenciaDeDocumento.PublicarAsync(Fabrica);
        using HttpResponseMessage rascunho = await EnviarComoCandidatoAsync(
            HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", null, null);
        rascunho.StatusCode.Should().Be(HttpStatusCode.OK, await rascunho.Content.ReadAsStringAsync());
        return processoId;
    }

    private Task<HttpResponseMessage> SalvarOuEnviarAsync(Guid processoId, bool enviar, string etag, string corpoJson) => enviar
        ? EnviarComoCandidatoAsync(HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/inscricao/envio", "recibo-da-inscricao", etag, corpoJson)
        : EnviarComoCandidatoAsync(HttpMethod.Put, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", etag, corpoJson);

    private async Task<string> LerEtagDaInscricaoAsync(Guid processoId)
    {
        using HttpResponseMessage resposta = await EnviarComoCandidatoAsync(
            HttpMethod.Get, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", null, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return resposta.Headers.ETag!.Tag;
    }

    private async Task<HttpResponseMessage> EnviarComoCandidatoAsync(HttpMethod metodo, string rota, string recurso, string? etag, string? corpoJson)
    {
        using HttpClient client = Fabrica.CreateClient();
        using HttpRequestMessage pedido = PedidoDoCandidato(metodo, rota, recurso);
        if (etag is not null)
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        }

        if (corpoJson is not null)
        {
            pedido.Content = new StringContent(corpoJson, System.Text.Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(pedido);
    }

    private static HttpRequestMessage PedidoDoCandidato(HttpMethod metodo, string rota, string recurso)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Dono);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", $"application/vnd.uniplus.{recurso}.v1+json");
        return pedido;
    }
}
