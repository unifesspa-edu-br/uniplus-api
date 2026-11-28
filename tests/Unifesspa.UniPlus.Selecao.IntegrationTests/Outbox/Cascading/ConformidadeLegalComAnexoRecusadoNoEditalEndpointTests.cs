namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDasRecusasDoDocumentoEDoTipoNoEdital;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusasDosAnexosEDoPeriodoNoEditalEndpointTests;

/// <summary>
/// A publicação e a retificação do edital, num processo sem fase que colete inscrição, com o período aceito, uma obrigatoriedade legal
/// que o processo não atende e um anexo cujo documento não existe: a resposta é 422 com a recusa da conformidade legal e, depois, a do
/// anexo, e nada é gravado.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ConformidadeLegalComAnexoRecusadoNoEditalEndpointTests
{
    private const string CodigoDaConformidade = "uniplus.selecao.processo_seletivo.conformidade_legal_insuficiente";
    private const string CodigoDoAnexo = "uniplus.selecao.anexo_do_edital.nao_encontrado";

    private readonly CascadingFixture _fixture;

    public ConformidadeLegalComAnexoRecusadoNoEditalEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com período aceito, obrigatoriedade legal não atendida e anexo de documento inexistente — 422 com a conformidade e o anexo, nessa ordem, e nada gravado")]
    public async Task Publicar_ConformidadeEAnexoInexistente_Retorna422ComAsDuasRecusas()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, Guid documentoEdital) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Publicar_ConformidadeEAnexoInexistente_Retorna422ComAsDuasRecusas));

        await ComRegraQueReprovaOProcessoAsync(api, async () =>
        {
            using HttpResponseMessage resposta = await PostPublicacaoAsync(client, processoId, CorpoDaPublicacaoComAnexoInexistente(documentoEdital));

            await ConferirConformidadeEAnexoAsync(resposta);
            (await ContarVersoesAsync(api, processoId)).Should().Be(0, "a recusa não deixou nada gravado");
        });
    }

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/retificacoes com período aceito, obrigatoriedade legal não atendida e anexo de documento inexistente — 422 com a conformidade e o anexo, nessa ordem, e nada gravado")]
    public async Task Retificar_ConformidadeEAnexoInexistente_Retorna422ComAsDuasRecusas()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, Guid documentoDaAbertura) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Retificar_ConformidadeEAnexoInexistente_Retorna422ComAsDuasRecusas));
        await PublicarAAberturaAsync(client, processoId, documentoDaAbertura);

        await ComRegraQueReprovaOProcessoAsync(api, async () =>
        {
            using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(
                client, processoId, CorpoDaRetificacaoComAnexoInexistente(documentoDaAbertura));

            await ConferirConformidadeEAnexoAsync(resposta);
            (await ContarVersoesAsync(api, processoId)).Should().Be(1, "a recusa não deixou nada gravado");
        });
    }

    private static object CorpoDaPublicacaoComAnexoInexistente(Guid documentoEditalId) => new
    {
        numero = "001/2026",
        documentoEditalId,
        periodoInscricaoInicio = PeriodoAceito.Inicio,
        periodoInscricaoFim = PeriodoAceito.Fim,
        anexos = AnexoDeDocumentoInexistente(),
        ato = AtoDoEdital(),
    };

    private static object CorpoDaRetificacaoComAnexoInexistente(Guid documentoEditalId) => new
    {
        motivo = "Correção do prazo de inscrição",
        numero = "001/2026-R1",
        documentoEditalId,
        periodoInscricaoInicio = PeriodoAceito.Inicio,
        periodoInscricaoFim = PeriodoAceito.Fim,
        anexos = AnexoDeDocumentoInexistente(),
        ato = AtoDoEdital(),
    };

    private static (DateTimeOffset Inicio, DateTimeOffset Fim) PeriodoAceito =>
        (new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3)), new DateTimeOffset(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3)));

    private static object[] AnexoDeDocumentoInexistente() => [new { documentoId = Guid.CreateVersion7(), nome = "Quadro de vagas" }];

    private static async Task PublicarAAberturaAsync(HttpClient client, Guid processoId, Guid documentoDaAbertura)
    {
        using HttpResponseMessage publicacao = await PostPublicarAsync(client, processoId, documentoDaAbertura, MakeIdempotencyKey(), comPeriodoDeInscricao: true);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
    }

    private static async Task ComRegraQueReprovaOProcessoAsync(CascadingApiFactory api, Func<Task> prova)
    {
        Guid regraId = await SemearRegraQueReprovaOProcessoAsync(api);
        try
        {
            await prova();
        }
        finally
        {
            await DesativarRegraAsync(api, regraId);
        }
    }

    private static async Task<Guid> SemearRegraQueReprovaOProcessoAsync(CascadingApiFactory api)
    {
        await TiposDeEtapaSeeder.SemearAsync(api.Services, ObrigatoriedadeLegalNaoAtendidaSeeder.TipoEtapaNaoOfertada);
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await ObrigatoriedadeLegalNaoAtendidaSeeder.SemearAsync(db, $"TEST_GATE_{Guid.CreateVersion7():N}".ToUpperInvariant());
    }

    // A regra vale para todos os tipos de processo e não tem fim de vigência: sem desativá-la, reprovaria os processos que os outros
    // testes da coleção publicam depois.
    private static async Task DesativarRegraAsync(CascadingApiFactory api, Guid regraId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        await PublicarProcessoSeletivoRecusasEndpointTests.DesativarRegraAsync(scope.ServiceProvider.GetRequiredService<UniPlusDbContext>(), regraId);
    }

    private static async Task<HttpResponseMessage> PostPublicacaoAsync(HttpClient client, Guid processoId, object corpo)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/publicacao", UriKind.Relative))
        {
            Content = JsonContent.Create(corpo),
        };
        AppendTestAuth(request);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", MakeIdempotencyKey());

        return await client.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>422 com a conformidade legal e o anexo, nessa ordem, comparando campo e código de cada um; o código da resposta é o da conformidade.</summary>
    private static async Task ConferirConformidadeEAnexoAsync(HttpResponseMessage resposta)
    {
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be(CodigoDaConformidade);

        recusa.Causas.Select(static causa => (causa.Campo, causa.Codigo)).Should().Equal(
            (null, CodigoDaConformidade), ("anexos[0].documentoId", CodigoDoAnexo));
    }
}
