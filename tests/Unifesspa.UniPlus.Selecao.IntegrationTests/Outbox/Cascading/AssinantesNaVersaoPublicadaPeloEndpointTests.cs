namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;

/// <summary>
/// Os assinantes de um documento de configuração importado, regravados pelo <c>PUT</c> do cronograma com a lista lida e outra data,
/// saem na versão publicada de cada fase, na ordem do documento, num processo publicado pelo HTTP contra Postgres real.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AssinantesNaVersaoPublicadaPeloEndpointTests(CascadingFixture fixture)
{
    private const string ContaA = "conta-ficticia-a";
    private const string ContaB = "conta-ficticia-b";
    private static readonly DateTimeOffset NovoFimDaInscricao = new(2026, 3, 21, 18, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Os assinantes do documento importado, devolvidos na regravação do cronograma, saem na versão publicada na ordem dele")]
    public async Task AssinantesImportadosERegravados_SaemNaVersaoPublicada()
    {
        Cenario cenario = await PrepararAsync(fixture.Factory);
        await using WebApplicationFactory<HostAssemblyMarker> hostComGeo = ClienteDoRascunhoDeTeste.HostComGeo(
            fixture, new FakeConferenciaEnderecoGeo().ComMunicipio("1504208", "PA", "Marabá"));
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAssinantesCadastradosDeTeste.Criar(
            hostComGeo, cenario.Ctx.Catalogos.UnidadeId, ContaA, ContaB);
        using HttpClient cliente = host.CreateClient();
        cenario.Ctx = cenario.Ctx with { Client = cliente };
        await ImportarOProcessoAsync(cenario, host);
        await RegravarOCronogramaMudandoUmaDataAsync(cenario);

        await PublicarEConfirmarV1Async(cenario);

        await ConferirAVersaoPublicadaAsync(cenario);
    }

    private static async Task ConferirAVersaoPublicadaAsync(Cenario cenario)
    {
        JsonArray fases = await FasesDaVersaoPublicadaAsync(cenario);
        AssinantesDaFase(fases, cenario.Ctx.Catalogos.FaseInscricaoId).Should().Equal(ContaB, ContaA);
        AssinantesDaFase(fases, cenario.Ctx.Catalogos.FaseDeResultadoId).Should().Equal(ContaA);
        FimDaFase(fases, cenario.Ctx.Catalogos.FaseInscricaoId).Should().Be(NovoFimDaInscricao);
    }

    // Publica um processo sem assinantes, exporta a configuração dele e a importa com assinantes; o cenário passa ao importado.
    private async Task ImportarOProcessoAsync(Cenario cenario, WebApplicationFactory<HostAssemblyMarker> host)
    {
        await ConfigurarTodasAsDimensoesAsync(cenario);
        await RecursoDoResultadoPeloEndpointDeTeste.DeclararRecursoDoResultadoAsync(cenario);
        await PublicarEConfirmarV1Async(cenario);

        Guid importado = await ProcessoImportadoComAssinantesDeTeste.ImportarAsync(
            fixture, new(fixture) { HostComGeoSubstituido = host }, cenario.Ctx.Catalogos.UnidadeId, cenario.Ctx.ProcessoId,
            [ContaB, ContaA], [ContaA]);

        cenario.Ctx = cenario.Ctx with { ProcessoId = importado };
    }

    private static async Task RegravarOCronogramaMudandoUmaDataAsync(Cenario cenario)
    {
        JsonArray lidas = (await LerProcessoComoJsonAsync(cenario.Ctx.Client, cenario.Ctx.ProcessoId))["cronogramaFases"]!.AsArray();
        AssinantesLidos(lidas, cenario.Ctx.Catalogos.FaseInscricaoId).Should().Equal(ContaB, ContaA);
        AssinantesLidos(lidas, cenario.Ctx.Catalogos.FaseDeResultadoId).Should().Equal(ContaA);

        await RecursoDoResultadoPeloEndpointDeTeste.DeclararRecursoDoResultadoAsync(cenario, fases =>
        {
            fases[0]!["fim"] = NovoFimDaInscricao;
            DevolverOsAssinantesLidos(lidas, fases[0]!);
            DevolverOsAssinantesLidos(lidas, fases[1]!);
        });
    }

    private static void DevolverOsAssinantesLidos(JsonArray lidas, JsonNode enviada)
    {
        enviada["assinantes"] = FaseLida(lidas, enviada["tipoFaseId"]!.GetValue<Guid>())["assinantes"]!.DeepClone();
    }

    private static JsonNode FaseLida(JsonArray lidas, Guid tipoDaFase) =>
        lidas.Single(fase => fase!["tipoFase"]!["origemId"]!.GetValue<Guid>() == tipoDaFase)!;

    private static string[] AssinantesLidos(JsonArray lidas, Guid tipoDaFase) =>
        [.. FaseLida(lidas, tipoDaFase)["assinantes"]!.AsArray().Select(static codigo => codigo!.GetValue<string>())];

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
