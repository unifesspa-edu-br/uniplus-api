namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoDaAnaliseDocumentalNaEtapaTests(CascadingFixture fixture)
{
    private const string Fase = "fase_habilitacao";
    private const string Etapa = "etapa_habilitacao";
    private const string TipoEtapa = "ETAPA_INCLUSAO_TESTE";

    [Fact]
    public async Task Retificar_EtapaDeAnaliseDocumentalSemMotivo_RecusaCoberturaInsuficiente()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_EtapaDeAnaliseDocumentalSemMotivo_RecusaCoberturaInsuficiente));
        await SemearCatalogosAsync();
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject enviado = original.DeepClone().AsObject();
        JsonObject etapa = AcrescentarEtapa(enviado);
        etapa["tiposDeDecisao"] = new JsonArray("ANALISE_DOCUMENTAL");
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado);
        await ConferirRecusaAsync(resposta);
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(original, atual).Should().BeTrue();
        etagAtual.Should().Be(etag);
        (await VersoesAsync(fixture, processo)).Should().Be(1);
    }

    [Fact]
    public async Task Retificar_EtapaDeAnaliseDocumentalComMotivoNoMesmoEnvio_GravaNovaVersao()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_EtapaDeAnaliseDocumentalComMotivoNoMesmoEnvio_GravaNovaVersao));
        await SemearCatalogosAsync();
        (JsonObject enviado, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject etapa = AcrescentarEtapa(enviado);
        string codigo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        MotivoDoCadastroDeTeste.IncluirNaEtapa(enviado, etapa, codigo);
        enviado["motivosDeDecisao"]!.AsArray()[^1]!["justificativaDaInclusao"] = "Necessário para a habilitação documental.";
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirVersaoAsync(cliente, processo, codigo);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
            erro.GetProperty("code").GetString() == "uniplus.selecao.motivo_de_decisao.cobertura_insuficiente"
            && erro.GetProperty("message").GetString()!.Contains("motivo desfavorável", StringComparison.OrdinalIgnoreCase), corpo);
    }

    private async Task ConferirVersaoAsync(HttpClient cliente, Guid processo, string codigo)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        atual["etapas"]!.AsArray().Should().Contain(e => e!["chave"]!.GetValue<string>() == Etapa);
        atual["motivosDeDecisao"]!.AsArray().Should().Contain(m => m!["codigo"]!.GetValue<string>() == codigo
            && m["etapaChave"]!.GetValue<string>() == Etapa && m["tipoDeDecisaoCodigo"]!.GetValue<string>() == "ANALISE_DOCUMENTAL");
        (await VersoesAsync(fixture, processo)).Should().Be(2);
    }

    private async Task SemearCatalogosAsync()
    {
        await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, TipoEtapa);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await banco.TiposFase.ToListAsync()).Exists(tipo => tipo.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> fase = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        fase.IsSuccess.Should().BeTrue(fase.Error?.Message);
        banco.TiposFase.Add(fase.Value!);
        await banco.SaveChangesAsync();
    }

    private static JsonObject AcrescentarEtapa(JsonObject documento)
    {
        AcrescentarFase(documento);
        JsonObject etapa = documento["etapas"]![0]!.DeepClone().AsObject();
        etapa.Remove("id");
        etapa["chave"] = Etapa;
        etapa["nome"] = "Habilitação documental";
        etapa["tipoEtapaCodigo"] = TipoEtapa;
        etapa["faseChave"] = Fase;
        etapa.Remove("tiposDeDecisao");
        etapa["bancas"] = new JsonArray(CriarBanca());
        documento["etapas"]!.AsArray().Add(etapa);
        return etapa;
    }

    private static void AcrescentarFase(JsonObject documento)
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(30);
        documento["cronograma"]!["fases"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = Fase,
            ["tipoFaseCodigo"] = "MATRICULA",
            ["unidadeResponsavelCodigo"] = "CGA",
            ["inicio"] = Formatar(inicio),
            ["fim"] = Formatar(inicio.AddDays(5)),
        });
    }

    private static JsonObject CriarBanca() => new()
    {
        ["chave"] = "banca_habilitacao",
        ["tipoBancaCodigo"] = "BANCA_ANALISE_DOCUMENTAL",
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
    };

    private static string Formatar(DateTimeOffset instante) => instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);
}
