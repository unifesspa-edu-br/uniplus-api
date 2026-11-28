namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// O valor de uma condição sobre fato do candidato viaja no MESMO formato nas duas leituras
/// que o carregam — o gatilho da exigência documental e o critério de desempate.
/// </summary>
/// <remarks>
/// Enquanto o critério de desempate desachatava a string, um valor de texto <c>"18"</c> voltava
/// como <c>18</c> e era reinterpretado como número na gravação seguinte, mudando qual ramo da
/// matriz operador × domínio o validaria. E obrigava o cliente a conhecer duas convenções para
/// o mesmo campo — que foi como a tela de desempate passou a ler em branco um critério
/// perfeitamente gravado.
/// </remarks>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ValorDeCondicaoNoGetTests
{
    private const string ProcessoMediaType = "application/vnd.uniplus.processo-seletivo.v1+json";

    private readonly CascadingFixture _fixture;

    public ValorDeCondicaoNoGetTests(CascadingFixture fixture) => _fixture = fixture;

    private static object[] CriterioPorPredicado(string? fato, string? operador, string? valor) =>
    [
        new
        {
            ordem = 1,
            regra = new { codigo = "DESEMPATE_CONDICAO_SOBRE_DADO", versao = "v1" },
            parametros = new { fato, operador, valor },
        },
    ];

    private async Task<(HttpClient Client, Guid ProcessoId, JsonDocument Processo)> GravarCorPretaEObterAsync()
    {
        (HttpClient client, Guid processoId) = await SemearAsync();

        HttpResponseMessage gravacao = await PutAsync(client, processoId, "criterios-desempate", CriterioPorPredicado("COR_RACA", "IGUAL", "PRETA"));
        gravacao.StatusCode.Should().Be(
            HttpStatusCode.NoContent,
            await gravacao.Content.ReadAsStringAsync());

        return (client, processoId, await ObterAsync(client, processoId));
    }

    [Fact(DisplayName = "O valor categórico do critério de desempate volta como texto JSON")]
    public async Task Get_ValorCategorico_VoltaComoTextoJson()
    {
        (_, _, JsonDocument doc) = await GravarCorPretaEObterAsync();
        using JsonDocument processo = doc;

        JsonElement parametros = processo.RootElement.GetProperty("criteriosDesempate")[0].GetProperty("parametros");

        parametros.GetProperty("valor").GetString().Should().Be(
            "\"PRETA\"", "é o mesmo texto JSON canônico que o gatilho da exigência documental usa");
    }

    [Fact(DisplayName = "O critério de desempate que voltou pelo GET é aceito de volta pelo mesmo PUT, sem transformação do cliente")]
    public async Task Get_ValorCategorico_RoundTripPeloMesmoPut()
    {
        (HttpClient client, Guid processoId, JsonDocument doc) = await GravarCorPretaEObterAsync();
        using JsonDocument processo = doc;
        JsonElement parametros = processo.RootElement.GetProperty("criteriosDesempate")[0].GetProperty("parametros");

        object[] devolta = CriterioPorPredicado(
            parametros.GetProperty("fato").GetString(),
            parametros.GetProperty("operador").GetProperty("codigo").GetString(),
            parametros.GetProperty("valor").GetString());

        (await PutAsync(client, processoId, "criterios-desempate", devolta))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "O operador enviado como objeto com código e rótulo é recusado como pedido malformado, sem repetir o rótulo")]
    public async Task Put_OperadorComoObjeto_RecusaComoMalformadoSemRepetirOValor()
    {
        const string rotuloEnviado = "texto-ficticio-do-operador";
        (HttpClient client, Guid processoId) = await SemearAsync();
        object[] criterio = CriterioComOperadorComoObjeto(rotuloEnviado);

        HttpResponseMessage resposta = await PutAsync(client, processoId, "criterios-desempate", criterio);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, corpo);
        corpo.Should().Contain("uniplus.requisicao.malformada").And.NotContain(rotuloEnviado);
    }

    private static object[] CriterioComOperadorComoObjeto(string rotulo) =>
    [
        new
        {
            ordem = 1,
            regra = new { codigo = "DESEMPATE_CONDICAO_SOBRE_DADO", versao = "v1" },
            parametros = new { fato = "COR_RACA", operador = new { codigo = "IGUAL", rotulo }, valor = "PRETA" },
        },
    ];

    private static async Task<HttpResponseMessage> PutAsync(
        HttpClient client, Guid processoId, string recurso, object corpo)
    {
        using HttpRequestMessage request = new(
            HttpMethod.Put,
            new Uri($"/api/selecao/processos-seletivos/{processoId}/{recurso}", UriKind.Relative))
        {
            Content = JsonContent.Create(corpo),
        };
        Autenticar(request);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await client.SendAsync(request).ConfigureAwait(false);
    }

    private static async Task<JsonDocument> ObterAsync(HttpClient client, Guid processoId)
    {
        using HttpRequestMessage request = new(
            HttpMethod.Get,
            new Uri($"/api/selecao/processos-seletivos/{processoId}", UriKind.Relative));
        Autenticar(request);
        request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(ProcessoMediaType));
        HttpResponseMessage resposta = await client.SendAsync(request).ConfigureAwait(false);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync().ConfigureAwait(false));
    }

    private async Task<(HttpClient Client, Guid ProcessoId)> SemearAsync()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);

        Guid processoId;
        await using (AsyncServiceScope scope = api.Services.CreateAsyncScope())
        {
            UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder
                .SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Valor de condição {Guid.CreateVersion7()}" });
            processoId = processo.Id;
        }

        return (api.CreateClient(), processoId);
    }

    private static void Autenticar(HttpRequestMessage request)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(
            TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
    }
}
