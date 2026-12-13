namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ComparacaoDaAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PeriodoDaAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoPeriodoComparacaoTests(CascadingFixture fixture)
{
    private const string Ausente = "uniplus.selecao.processo_seletivo.periodo_inscricao_obrigatorio_sem_fase_de_coleta";
    private const string NaoInformavel = "uniplus.selecao.processo_seletivo.periodo_inscricao_nao_informavel";
    private const string Conformidade = "uniplus.selecao.processo_seletivo.conformidade_legal_insuficiente";

    [Fact]
    public async Task Analisar_SemColetaEPeriodoAusente_RecusaOsDoisExtremosComoOEnvio()
    {
        (HttpClient client, Guid id, Guid edital) = await PublicadoSemColetaAsync(fixture, nameof(Analisar_SemColetaEPeriodoAusente_RecusaOsDoisExtremosComoOEnvio));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        (HttpResponseMessage a, HttpResponseMessage e) = await CompararAsync(client, id, edital, documento, etag, []);
        using (a) using (e)
        {
            (string?, string?)[] esperadas = [(Ausente, "periodoInscricaoInicio"), (Ausente, "periodoInscricaoFim")];
            (await RecusasAsync(a, HttpStatusCode.OK)).Should().Equal(esperadas);
            (await RecusasAsync(e, HttpStatusCode.UnprocessableEntity)).Should().Equal(esperadas);
        }
    }

    [Fact]
    public async Task Analisar_ComColetaEPeriodoInformado_RecusaComoOEnvio()
    {
        (HttpClient client, Guid id, Guid edital) = await PublicadoAsync(fixture, nameof(Analisar_ComColetaEPeriodoInformado_RecusaComoOEnvio));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        (HttpResponseMessage a, HttpResponseMessage e) = await CompararAsync(client, id, edital, documento, etag, Periodo());
        using (a) using (e)
        {
            (string?, string?)[] esperadas = [(NaoInformavel, "periodoInscricaoInicio"), (NaoInformavel, "periodoInscricaoFim")];
            (await RecusasAsync(a, HttpStatusCode.OK)).Should().Equal(esperadas);
            (await RecusasAsync(e, HttpStatusCode.UnprocessableEntity)).Should().Equal(esperadas);
        }
    }

    [Fact]
    public async Task Analisar_SemColetaEPeriodoValido_AvaliaConformidadeComoOEnvio()
    {
        (HttpClient client, Guid id, Guid edital) = await PublicadoSemColetaAsync(fixture, nameof(Analisar_SemColetaEPeriodoValido_AvaliaConformidadeComoOEnvio));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        Guid regra = await SemearRegraAsync(fixture.Factory);
        try { await ConferirConformidadeAsync(client, id, edital, documento, etag); }
        finally { await DesativarRegraAsync(fixture.Factory, regra); }
    }

    private static async Task ConferirConformidadeAsync(HttpClient client, Guid id, Guid edital, JsonObject documento, string etag)
    {
        (HttpResponseMessage a, HttpResponseMessage e) = await CompararAsync(client, id, edital, documento, etag, Periodo());
        using (a) using (e)
        {
            (string?, string?)[] esperadas = [(Conformidade, null)];
            (await RecusasAsync(a, HttpStatusCode.OK)).Should().Equal(esperadas);
            (await RecusasAsync(e, HttpStatusCode.UnprocessableEntity)).Should().Equal(esperadas);
        }
    }

    private static JsonObject Periodo() => new()
    {
        ["periodoInscricaoInicio"] = "2026-02-01T00:00:00-03:00",
        ["periodoInscricaoFim"] = "2026-02-28T23:59:59-03:00",
    };
}
