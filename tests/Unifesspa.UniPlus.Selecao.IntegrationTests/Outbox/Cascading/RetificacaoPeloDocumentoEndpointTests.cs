namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// O envio único da retificação pelo endpoint, no host real: a precondição do <c>If-Match</c> antes do corpo, o corte que só aceita
/// prazo, a antecipação recusada e as duas retificações sobre a mesma versão, sem deixar versão nova nas recusas.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class RetificacaoPeloDocumentoEndpointTests
{
    private const string CodigoDoCorte = "uniplus.selecao.retificacao.alteracao_ainda_nao_aceita";

    private readonly CascadingFixture _fixture;

    public RetificacaoPeloDocumentoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Sem If-Match a retificação é recusada com 428 e nada é gravado")]
    public async Task SemIfMatch_Retorna428()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(SemIfMatch_Retorna428));
        using HttpRequestMessage pedido = await PedidoSemIfMatchAsync(client, processoId, documento);

        using HttpResponseMessage resposta = await client.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired, await resposta.Content.ReadAsStringAsync());
        await ConferirTextoAsync(resposta, "Não foi possível conferir se o processo seletivo está atualizado", "Exporte de novo a versão atual do processo e tente de novo.");
        (await VersoesAsync(_fixture, processoId)).Should().Be(1);
    }

    [Fact(DisplayName = "If-Match de outra versão é recusado com 412 e nada é gravado")]
    public async Task IfMatchDeOutraVersao_Retorna412()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(IfMatchDeOutraVersao_Retorna412));
        using HttpRequestMessage pedido = await PedidoSemIfMatchAsync(client, processoId, documento);
        pedido.Headers.TryAddWithoutValidation("If-Match", "\"de-outra-versao\"");

        using HttpResponseMessage resposta = await client.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, await resposta.Content.ReadAsStringAsync());
        await ConferirTextoAsync(resposta, "O processo seletivo foi alterado depois que você o abriu", "Exporte de novo a versão atual do processo e refaça a retificação.");
        (await VersoesAsync(_fixture, processoId)).Should().Be(1);
    }

    [Fact(DisplayName = "O documento sem mudança é aceito com 204, devolve o ETag da versão nova e cria a versão 2")]
    public async Task DocumentoSemMudanca_Retorna204ComOETagNovo()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(DocumentoSemMudanca_Retorna204ComOETagNovo));
        (_, string etagAntes) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);

        using HttpResponseMessage resposta = await RetificarAsync(client, processoId, documento);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().NotBeNull();
        (await VersoesAsync(_fixture, processoId)).Should().Be(2);
        (_, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        resposta.Headers.ETag!.Tag.Should().Be(etagDepois);
        etagDepois.Should().NotBe(etagAntes);
    }

    [Fact(DisplayName = "Sem If-Match e com o corpo malformado a resposta é 428, e o corpo não chega a ser lido")]
    public async Task SemIfMatchComCorpoMalformado_Retorna428()
    {
        (HttpClient client, Guid processoId, _) = await PublicadoAsync(_fixture, nameof(SemIfMatchComCorpoMalformado_Retorna428));
        using HttpRequestMessage pedido = PedidoComCorpoMalformado(processoId);

        using HttpResponseMessage resposta = await client.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired, await resposta.Content.ReadAsStringAsync());
        (await VersoesAsync(_fixture, processoId)).Should().Be(1);
    }

    [Fact(DisplayName = "If-Match malformado e com o corpo malformado a resposta é 400 do cabeçalho, e nada é gravado")]
    public async Task IfMatchMalformadoComCorpoMalformado_Retorna400()
    {
        (HttpClient client, Guid processoId, _) = await PublicadoAsync(_fixture, nameof(IfMatchMalformadoComCorpoMalformado_Retorna400));
        using HttpRequestMessage pedido = PedidoComCorpoMalformado(processoId);
        pedido.Headers.TryAddWithoutValidation("If-Match", "sem-aspas");

        using HttpResponseMessage resposta = await client.SendAsync(pedido);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, corpo);
        corpo.Should().Contain("malformada", "a recusa é a do cabeçalho, e não a do corpo");
        (await VersoesAsync(_fixture, processoId)).Should().Be(1);
    }

    [Fact(DisplayName = "Duas retificações sobre a mesma versão terminam em exatamente um 204 e um 412, e a cadeia fica com duas versões")]
    public async Task DuasRetificacoesSobreAMesmaVersao_UmaRecebe204EAOutra412()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(DuasRetificacoesSobreAMesmaVersao_UmaRecebe204EAOutra412));
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        using HttpRequestMessage primeiro = PedidoSobreAVersaoLida(processoId, documento, configuracao, etag);
        using HttpRequestMessage segundo = PedidoSobreAVersaoLida(processoId, documento, configuracao, etag);

        HttpResponseMessage[] respostas = await Task.WhenAll(client.SendAsync(primeiro), client.SendAsync(segundo));

        respostas.Select(static r => r.StatusCode).Order().Should().Equal(HttpStatusCode.NoContent, HttpStatusCode.PreconditionFailed);
        (await VersoesAsync(_fixture, processoId)).Should().Be(2);
        foreach (HttpResponseMessage resposta in respostas)
        {
            resposta.Dispose();
        }
    }

    [Fact(DisplayName = "Mudar um valor que não é início nem fim, fora dos prazos, é recusado com 422, o código do corte e o ponteiro do valor")]
    public async Task ValorForaDosPrazos_Retorna422ComOCodigoDoCorteENoPonteiroDoValor()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(ValorForaDosPrazos_Retorna422ComOCodigoDoCorteENoPonteiroDoValor));
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        configuracao["cronograma"]!["fases"]![0]!["unidadeResponsavelCodigo"] = "OUTRA_UNIDADE";

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(client, processoId, documento, configuracao);

        await ConferirRecusaDoCorteAsync(resposta, "/cronograma/fases/0/unidadeResponsavelCodigo");
        (await VersoesAsync(_fixture, processoId)).Should().Be(1);
    }

    [Fact(DisplayName = "Mudar a justificativa de um motivo mantido é aceito e a justificativa gravada na inclusão continua a mesma")]
    public async Task JustificativaDeMotivoMantido_EAceitaESemEfeito()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(JustificativaDeMotivoMantido_EAceitaESemEfeito));
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        JsonNode motivo = configuracao["motivosDeDecisao"]!.AsArray().First()!;
        string? original = motivo["justificativaDaInclusao"]?.GetValue<string>();
        motivo["justificativaDaInclusao"] = "Justificativa reescrita na retificação";

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(client, processoId, documento, configuracao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject depois, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        depois["motivosDeDecisao"]!.AsArray().First()!["justificativaDaInclusao"]?.GetValue<string>().Should().Be(original);
    }

    [Fact(DisplayName = "Antecipar o término de uma fase que já começou é recusado com 422 e nada é gravado")]
    public async Task AntecipacaoDeFase_Retorna422SemGravar()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(AntecipacaoDeFase_Retorna422SemGravar));
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        MudarOFimDaPrimeiraFase(configuracao, -1);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(client, processoId, documento, configuracao);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.ToString().Should().Contain("/cronograma/fases/0/fim").And.Contain("antecipado");
        (await VersoesAsync(_fixture, processoId)).Should().Be(1);
    }

    private static async Task ConferirTextoAsync(HttpResponseMessage resposta, string titulo, string detalhe)
    {
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        TextoSemTermosTecnicosDeTeste.Conferir(problema.GetProperty("title").GetString()!, titulo);
        TextoSemTermosTecnicosDeTeste.Conferir(problema.GetProperty("detail").GetString()!, detalhe);
    }

    private static async Task ConferirRecusaDoCorteAsync(HttpResponseMessage resposta, string ponteiro)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Where(static e => e.GetProperty("code").GetString() == CodigoDoCorte)
            .Select(static e => e.GetProperty("field").GetString())
            .Should().Contain(campo => campo!.StartsWith(ponteiro, StringComparison.Ordinal), $"o corte aponta o valor que a retificação ainda não aceita mudar; veio {corpo}");
    }

    private static HttpRequestMessage PedidoSobreAVersaoLida(Guid processoId, Guid documento, JsonObject configuracao, string etag)
    {
        JsonObject corpo = CorpoDa(documento);
        corpo["configuracao"] = configuracao.DeepClone();

        return EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processoId, corpo, etag, Guid.CreateVersion7().ToString("N"));
    }

    private static HttpRequestMessage PedidoComCorpoMalformado(Guid processoId)
    {
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/retificacoes", UriKind.Relative))
        {
            Content = new StringContent("{ isto não é JSON", Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(
            Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.AuthorizationScheme,
            Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));

        return pedido;
    }

    private static Task<HttpResponseMessage> RetificarAsync(HttpClient client, Guid processoId, Guid documento) =>
        PublicacaoPeloEndpointDeTeste.RetificarAsync(client, processoId, documento);

    private static async Task<HttpRequestMessage> PedidoSemIfMatchAsync(HttpClient client, Guid processoId, Guid documento)
    {
        HttpRequestMessage pedido = await EnvioUnicoDaRetificacaoDeTeste.PedidoAsync(client, processoId, CorpoDa(documento));
        pedido.Headers.Remove("If-Match");

        return pedido;
    }
}
