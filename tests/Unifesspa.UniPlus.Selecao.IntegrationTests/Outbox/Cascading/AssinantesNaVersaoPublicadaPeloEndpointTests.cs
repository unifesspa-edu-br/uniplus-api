namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;

/// <summary>
/// Os assinantes gravados pelo <c>PUT</c> do cronograma, num processo configurado e publicado pelo HTTP contra Postgres real, saem
/// na versão publicada de cada fase, na ordem enviada, também depois de o cronograma ser regravado com a lista lida e outra data.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AssinantesNaVersaoPublicadaPeloEndpointTests(CascadingFixture fixture)
{
    private const string ContaA = "conta-ficticia-a";
    private const string ContaB = "conta-ficticia-b";
    private static readonly DateTimeOffset NovoFimDaInscricao = new(2026, 3, 21, 18, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Os assinantes de cada fase, devolvidos na regravação do cronograma, saem na versão publicada na ordem enviada")]
    public async Task AssinantesRegravados_SaemNaVersaoPublicada()
    {
        Cenario cenario = await PrepararAsync(fixture.Factory);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAssinantesCadastradosDeTeste.Criar(
            fixture, cenario.Ctx.Catalogos.UnidadeId, ContaA, ContaB);
        using HttpClient cliente = host.CreateClient();
        cenario.Ctx = cenario.Ctx with { Client = cliente };
        await ConfigurarTodasAsDimensoesAsync(cenario);
        await GravarOsAssinantesEMudarUmaDataAsync(cenario);

        await PublicarEConfirmarV1Async(cenario);

        JsonArray fases = await FasesDaVersaoPublicadaAsync(cenario);
        AssinantesDaFase(fases, cenario.Ctx.Catalogos.FaseInscricaoId).Should().Equal(ContaB, ContaA);
        AssinantesDaFase(fases, cenario.Ctx.Catalogos.FaseDeResultadoId).Should().Equal(ContaA);
        FimDaFase(fases, cenario.Ctx.Catalogos.FaseInscricaoId).Should().Be(NovoFimDaInscricao);
    }

    private static async Task GravarOsAssinantesEMudarUmaDataAsync(Cenario cenario)
    {
        await RecursoDoResultadoPeloEndpointDeTeste.DeclararRecursoDoResultadoAsync(cenario, static fases =>
        {
            fases[0]!["assinantes"] = new JsonArray(ContaB, ContaA);
            fases[1]!["assinantes"] = new JsonArray(ContaA);
        });
        JsonArray lidas = (await LerProcessoComoJsonAsync(cenario.Ctx.Client, cenario.Ctx.ProcessoId))["cronogramaFases"]!.AsArray();

        await RecursoDoResultadoPeloEndpointDeTeste.DeclararRecursoDoResultadoAsync(cenario, fases =>
        {
            fases[0]!["fim"] = NovoFimDaInscricao;
            DevolverOsAssinantesLidos(lidas, fases[0]!);
            DevolverOsAssinantesLidos(lidas, fases[1]!);
        });
    }

    private static void DevolverOsAssinantesLidos(JsonArray lidas, JsonNode enviada)
    {
        Guid tipo = enviada["tipoFaseId"]!.GetValue<Guid>();
        JsonNode lida = lidas.Single(fase => fase!["tipoFase"]!["origemId"]!.GetValue<Guid>() == tipo)!;
        enviada["assinantes"] = lida["assinantes"]!.DeepClone();
    }

    private static async Task<JsonArray> FasesDaVersaoPublicadaAsync(Cenario cenario)
    {
        string registro = (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Api.Services, cenario.Ctx.ProcessoId))[^1].ConfiguracaoCongelada;

        return JsonNode.Parse(registro)!["cronogramaFases"]!["fases"]!.AsArray();
    }

    private static DateTimeOffset FimDaFase(JsonArray fases, Guid tipoDaFase) => FaseDoTipo(fases, tipoDaFase)["fim"]!.GetValue<DateTimeOffset>();

    private static JsonNode FaseDoTipo(JsonArray fases, Guid tipoDaFase) =>
        fases.Single(fase => fase!["tipoFaseOrigemId"]!.GetValue<Guid>() == tipoDaFase)!;

    private static string[] AssinantesDaFase(JsonArray fases, Guid tipoDaFase) =>
        [.. FaseDoTipo(fases, tipoDaFase)["assinantes"]!.AsArray().Select(static codigo => codigo!.GetValue<string>())];
}
