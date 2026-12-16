namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComAtosEBancaNaFaseIncluidaTests(CascadingFixture fixture)
{
    private const string Fase = "fase_nova_atos_banca";
    private const string Etapa = "etapa_nova_atos_banca";
    private const string Banca = "banca_nova";
    private const string TipoEtapa = "ETAPA_INCLUSAO_TESTE";
    private const string TipoBanca = "BANCA_ANALISE_DOCUMENTAL";
    private const string Ato = "RESULTADO_INCLUSAO_TESTE";
    private const string OutroAto = "RESULTADO_MATRICULA_TESTE";

    [Fact]
    public async Task Retificar_FaseFuturaComPublicacaoBancaEEtapa_PreservaAnteriorEGravaNovaVersao()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_FaseFuturaComPublicacaoBancaEEtapa_PreservaAnteriorEGravaNovaVersao));
        await SemearCatalogosAsync();
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        VersaoConfiguracao anterior = (await VersoesEmOrdemAsync(fixture, processo))[0];
        JsonObject alterado = original.DeepClone().AsObject();
        await PrepararParteNovaAsync(alterado);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirVersoesAsync(cliente, processo, original, etag, anterior);
    }

    private async Task PrepararParteNovaAsync(JsonObject documento)
    {
        AcrescentarPartes(documento);
        MotivoDoCadastroDeTeste.IncluirNaFaseDeProcessoPublicado(documento, documento["cronograma"]!["fases"]!.AsArray()[^1]!.AsObject(), await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services));
    }

    private async Task ConferirVersoesAsync(HttpClient cliente, Guid processo, JsonObject original, string etag, VersaoConfiguracao anterior)
    {
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        etagAtual.Should().NotBe(etag);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        ConferirExportacaoAtual(original, atual);
        (JsonObject antiga, string etagAntiga) = await ExportarPrimeiraAsync(cliente, processo);
        JsonNode.DeepEquals(original, antiga).Should().BeTrue();
        etagAntiga.Should().Be(etag);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(2);
        versoes[0].Id.Should().Be(anterior.Id);
        versoes[0].AtoCriadorId.Should().Be(anterior.AtoCriadorId);
        versoes[0].HashConfiguracao.Should().Be(anterior.HashConfiguracao);
        versoes[0].ConfiguracaoCongeladaCanonica.Should().Equal(anterior.ConfiguracaoCongeladaCanonica);
        await ConferirBancoAsync(processo, atual);
    }

    private static void ConferirExportacaoAtual(JsonObject original, JsonObject atual)
    {
        ConferirPartes(original["cronograma"]!["fases"]!.AsArray(), atual["cronograma"]!["fases"]!.AsArray(), Fase);
        ConferirPartes(original["etapas"]!.AsArray(), atual["etapas"]!.AsArray(), Etapa);
        JsonNode fase = atual["cronograma"]!["fases"]!.AsArray()[^1]!;
        JsonArray publicacoes = fase["publicacoesPrevistas"]!.AsArray();
        publicacoes.Should().HaveCount(2);
        publicacoes.Should().Contain(p => p!["atoCodigo"]!.GetValue<string>() == Ato && p["papel"]!.GetValue<string>() == "DEFINITIVO");
        publicacoes.Should().Contain(p => p!["atoCodigo"]!.GetValue<string>() == OutroAto && p["papel"]!.GetValue<string>() == "DEFINITIVO");
        JsonNode banca = fase["bancasRequeridas"]!.AsArray().Should().ContainSingle().Subject!;
        banca["chave"]!.GetValue<string>().Should().Be(Banca);
        banca["tipoBancaCodigo"]!.GetValue<string>().Should().Be(TipoBanca);
        banca["regraDeDeliberacao"]!["integrantes"]!.GetValue<int>().Should().Be(3);
        atual["etapas"]!.AsArray()[^1]!["faseChave"]!.GetValue<string>().Should().Be(Fase);
    }

    private async Task SemearCatalogosAsync()
    {
        string sufixo = Guid.CreateVersion7().ToString("N")[^8..];
        await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, sufixo);
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, TipoEtapa);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await CatalogosDoEnvelopeFechado.GarantirTipoDeAtoDeResultadoAsync(db, Ato, "Resultado da inclusão");
        await CatalogosDoEnvelopeFechado.GarantirTipoDeAtoDeResultadoAsync(db, OutroAto, "Resultado da matrícula");
        await db.SaveChangesAsync();
        if ((await db.TiposFase.ToListAsync()).Exists(t => t.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> tipo = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        tipo.IsSuccess.Should().BeTrue(tipo.Error?.Message);
        db.TiposFase.Add(tipo.Value!);
        await db.SaveChangesAsync();
    }

    private static void AcrescentarPartes(JsonObject documento)
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(30);
        documento["cronograma"]!["fases"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = Fase,
            ["tipoFaseCodigo"] = "MATRICULA",
            ["unidadeResponsavelCodigo"] = "CEPS",
            ["inicio"] = Formatar(inicio),
            ["fim"] = Formatar(inicio.AddDays(5)),
            ["publicacoesPrevistas"] = new JsonArray(new JsonObject { ["atoCodigo"] = Ato, ["papel"] = "DEFINITIVO" },
                new JsonObject { ["atoCodigo"] = OutroAto, ["papel"] = "DEFINITIVO" }),
            ["bancasRequeridas"] = new JsonArray(BancaDaFase()),
        });
        AcrescentarEtapa(documento);
    }

    private static JsonObject BancaDaFase() => new()
    {
        ["chave"] = Banca,
        ["tipoBancaCodigo"] = TipoBanca,
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
    };

    private static void AcrescentarEtapa(JsonObject documento)
    {
        JsonObject etapa = documento["etapas"]![0]!.DeepClone().AsObject();
        etapa.Remove("id");
        etapa["chave"] = Etapa;
        etapa["nome"] = "Avaliação adicional";
        etapa["tipoEtapaCodigo"] = TipoEtapa;
        etapa["faseChave"] = Fase;
        documento["etapas"]!.AsArray().Add(etapa);
    }

    private static string Formatar(DateTimeOffset instante) => instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

    private static void ConferirPartes(JsonArray anteriores, JsonArray atuais, string chaveNova)
    {
        atuais.Count.Should().Be(anteriores.Count + 1);
        for (int i = 0; i < anteriores.Count; i++)
        {
            atuais[i]!["id"]!.GetValue<Guid>().Should().Be(anteriores[i]!["id"]!.GetValue<Guid>());
            atuais[i]!["chave"]!.GetValue<string>().Should().Be(anteriores[i]!["chave"]!.GetValue<string>());
        }
        atuais[^1]!["chave"]!.GetValue<string>().Should().Be(chaveNova);
    }

    private async Task ConferirBancoAsync(Guid processo, JsonObject atual)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<FaseCronograma> fases = await db.FasesCronograma.AsNoTracking().Where(f => f.ProcessoSeletivoId == processo).OrderBy(f => f.Ordem).ToListAsync();
        List<EtapaProcesso> etapas = await db.EtapasProcesso.AsNoTracking().Where(e => e.ProcessoSeletivoId == processo).OrderBy(e => e.Ordem).ToListAsync();
        FaseCronograma fase = fases[^1];
        EtapaProcesso etapa = etapas[^1];
        fase.Chave.Valor.Should().Be(Fase);
        fase.Id.Should().Be(atual["cronograma"]!["fases"]!.AsArray()[^1]!["id"]!.GetValue<Guid>());
        etapa.Chave.Valor.Should().Be(Etapa);
        etapa.Id.Should().Be(atual["etapas"]!.AsArray()[^1]!["id"]!.GetValue<Guid>());
        etapa.FaseCodigo.Should().Be(fase.Codigo);
        await ConferirPartesDaFaseAsync(db, fase.Id, atual);
    }

    private static async Task ConferirPartesDaFaseAsync(UniPlusDbContext db, Guid faseId, JsonObject atual)
    {
        List<ProdutoDaFase> produtos = await db.Set<ProdutoDaFase>().AsNoTracking().Where(p => p.FaseCronogramaId == faseId).ToListAsync();
        produtos.Should().HaveCount(2).And.OnlyContain(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo);
        produtos.Select(p => p.AtoCodigo).Should().BeEquivalentTo([Ato, OutroAto]);
        BancaRequerida banca = await db.Set<BancaRequerida>().AsNoTracking().SingleAsync(b => b.FaseCronogramaId == faseId);
        banca.Chave.Valor.Should().Be(Banca);
        banca.Id.Should().Be(atual["cronograma"]!["fases"]!.AsArray()[^1]!["bancasRequeridas"]![0]!["id"]!.GetValue<Guid>());
        banca.Tipo.Codigo.Should().Be(TipoDeBanca.AnaliseDocumental);
        banca.RegraDeDeliberacao.Should().NotBeNull();
        banca.RegraDeDeliberacao!.Integrantes.Should().Be(3);
        banca.RegraDeDeliberacao.Quorum.Should().Be(2);
    }

    private static async Task<(JsonObject, string)> ExportarPrimeiraAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao?versao=1", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject(), resposta.Headers.ETag!.Tag);
    }
}
