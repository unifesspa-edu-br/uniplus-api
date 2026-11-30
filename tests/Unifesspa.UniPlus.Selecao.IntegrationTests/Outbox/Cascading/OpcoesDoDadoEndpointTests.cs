namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// As opções que o processo configura para um dado com opções do processo, como as edições do ENEM
/// aceitas, gravadas pela rota do dado, voltam na leitura do processo, mesmo que nenhum formulário colete o dado ainda.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class OpcoesDoDadoEndpointTests
{
    private readonly CascadingFixture _fixture;

    public OpcoesDoDadoEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "GET /processos-seletivos/{id} devolve as edições do ENEM declaradas, na ordem, sem o formulário coletá-las")]
    public async Task Obter_EdicoesDeclaradas_VoltamNaLeitura()
    {
        Guid processoId = await SemearProcessoDoEnemAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        await DefinaFormularioSemItensAsync(client, processoId);
        await DeclareAsEdicoesDoEnemAsync(client, processoId);
        using JsonDocument processo = await LeiaOProcessoAsync(client, processoId);

        ConfiraQueNenhumFormularioColetaAsEdicoes(processo);
        ConfiraAsEdicoesDeclaradasNaOrdem(processo);
    }

    [Fact(DisplayName = "PUT na rota antiga das opções por fato não existe mais")]
    public async Task Put_RotaAntigaDasOpcoesPorFato_DevolveNaoEncontrado()
    {
        Guid processoId = await SemearProcessoDoEnemAsync();
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(HttpMethod.Put, $"/api/selecao/processos-seletivos/{processoId}/fatos/EDICOES_DO_ENEM/opcoes");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        request.Content = JsonContent.Create(new { opcoes = new[] { new { codigo = "2026", rotulo = "ENEM 2026" } } });

        HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "PUT das opções do dado sem Idempotency-Key é recusado")]
    public async Task Put_SemChaveDeIdempotencia_Recusa()
    {
        Guid processoId = await SemearProcessoDoEnemAsync();
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(HttpMethod.Put, $"/api/selecao/processos-seletivos/{processoId}/dados/EDICOES_DO_ENEM/opcoes");
        request.Content = JsonContent.Create(new { opcoes = new[] { new { codigo = "2026", rotulo = "ENEM 2026" } } });

        HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "PUT das opções do dado com lista ausente e opção sem rótulo devolve 422 sem gravar")]
    public async Task Put_ListaAusente_Recusa422()
    {
        Guid processoId = await SemearProcessoDoEnemAsync();
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(HttpMethod.Put, $"/api/selecao/processos-seletivos/{processoId}/dados/EDICOES_DO_ENEM/opcoes");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        request.Content = JsonContent.Create(new { quantidadeMinimaDeEscolhas = 1 });

        HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task DefinaFormularioSemItensAsync(HttpClient client, Guid processoId) =>
        await PutSemConteudoAsync(client, $"/api/selecao/admin/processos-seletivos/{processoId}/formularios/INSCRICAO/itens",
            new { itens = Array.Empty<object>(), grupos = Array.Empty<object>() });

    private static async Task DeclareAsEdicoesDoEnemAsync(HttpClient client, Guid processoId) =>
        await PutSemConteudoAsync(client, $"/api/selecao/processos-seletivos/{processoId}/dados/EDICOES_DO_ENEM/opcoes",
            new { opcoes = new[] { new { codigo = "2026", rotulo = "ENEM 2026" }, new { codigo = "2025", rotulo = "ENEM 2025" } }, quantidadeMinimaDeEscolhas = 1, quantidadeMaximaDeEscolhas = 2 });

    private static async Task PutSemConteudoAsync(HttpClient client, string rota, object corpo)
    {
        using HttpRequestMessage request = Requisicao(HttpMethod.Put, rota);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        request.Content = JsonContent.Create(corpo);
        HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<JsonDocument> LeiaOProcessoAsync(HttpClient client, Guid processoId)
    {
        using HttpRequestMessage request = Requisicao(HttpMethod.Get, $"/api/selecao/processos-seletivos/{processoId}");
        request.Headers.Accept.ParseAdd("application/vnd.uniplus.processo-seletivo.v1+json");
        HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
    }

    private static void ConfiraQueNenhumFormularioColetaAsEdicoes(JsonDocument processo) =>
        processo.RootElement.GetProperty("formularios").EnumerateArray()
            .SelectMany(static f => FormularioNaRespostaDoProcesso.Itens(f))
            .Select(static f => f.GetProperty("fatoCodigo").GetString())
            .Should().NotContain("EDICOES_DO_ENEM");

    private static void ConfiraAsEdicoesDeclaradasNaOrdem(JsonDocument processo)
    {
        JsonElement edicoes = processo.RootElement.GetProperty("opcoesDosDados").EnumerateArray()
            .Single(static o => o.GetProperty("dadoCodigo").GetString() == "EDICOES_DO_ENEM");
        edicoes.GetProperty("opcoes").EnumerateArray()
            .Select(static o => (o.GetProperty("codigo").GetString(), o.GetProperty("rotulo").GetString(), o.TryGetProperty("ordem", out _)))
            .Should().Equal(("2026", "ENEM 2026", false), ("2025", "ENEM 2025", false));
        edicoes.GetProperty("quantidadeMinimaDeEscolhas").GetInt32().Should().Be(1);
        edicoes.GetProperty("quantidadeMaximaDeEscolhas").GetInt32().Should().Be(2);
    }

    private async Task<Guid> SemearProcessoDoEnemAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoEnemComCalculoLocalSeeder.SemearAsync(
            db, $"Opções declaradas {Guid.CreateVersion7()}", ofertaComGrupo: true);
        return processo.Id;
    }

    private static HttpRequestMessage Requisicao(HttpMethod metodo, string rota)
    {
        HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        ApoioDaPublicacaoDoProcessoSeletivo.AppendTestAuth(request);
        return request;
    }
}
