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
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComRecursoNaFaseIncluidaTests(CascadingFixture fixture)
{
    private const string Fase = "fase_nova_banca";
    private const string Etapa = "etapa_nova_banca";
    private const string TipoEtapa = "ETAPA_INCLUSAO_TESTE";

    [Fact]
    public async Task Retificar_BancaInexistenteNaFaseNova_RecusaNaPosicaoSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_BancaInexistenteNaFaseNova_RecusaNaPosicaoSemGravar));
        await SemearFaseAsync();
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, TipoEtapa);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterado = original.DeepClone().AsObject();
        int posicao = alterado["cronograma"]!["fases"]!.AsArray().Count;
        AcrescentarPartes(alterado);
        Estado antes = await EstadoAsync(processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        await ConferirRecusaAsync(resposta, posicao);
        (await EstadoAsync(processo)).Should().Be(antes);
        await ConferirExportacaoAsync(cliente, processo, original, etag);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, int posicao)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        string ponteiro = $"/cronograma/fases/{posicao}/bancasRequeridas/0";
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(e =>
            e.GetProperty("code").GetString() == "uniplus.selecao.fase_cronograma.tipo_banca_nao_encontrado"
            && (e.GetProperty("field").GetString() == ponteiro
                || e.GetProperty("field").GetString()!.StartsWith(ponteiro + "/", StringComparison.Ordinal)));
    }

    private static async Task ConferirExportacaoAsync(HttpClient cliente, Guid processo, JsonObject original, string etag)
    {
        (JsonObject depois, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(original, depois).Should().BeTrue();
        etagDepois.Should().Be(etag);
    }

    private async Task SemearFaseAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await db.TiposFase.ToListAsync()).Exists(t => t.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> fase = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        fase.IsSuccess.Should().BeTrue(fase.Error?.Message);
        db.TiposFase.Add(fase.Value!);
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
            ["bancasRequeridas"] = new JsonArray(new JsonObject
            {
                ["chave"] = "banca_inexistente",
                ["tipoBancaCodigo"] = "BANCA_INEXISTENTE_TESTE",
                ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
            }),
        });
        AcrescentarEtapa(documento);
    }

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

    private async Task<Estado> EstadoAsync(Guid processo)
    {
        await AguardarAPublicacaoAssentadaAsync(fixture, processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid[] fases = await db.FasesCronograma.Where(f => f.ProcessoSeletivoId == processo).Select(f => f.Id).ToArrayAsync();
        Guid[] etapas = await db.EtapasProcesso.Where(e => e.ProcessoSeletivoId == processo).Select(e => e.Id).ToArrayAsync();
        return new(fases.Length, etapas.Length, await db.AtosDoProcesso.CountAsync(a => a.ProcessoSeletivoId == processo),
            await db.Set<ProdutoDaFase>().CountAsync(p => fases.Contains(p.FaseCronogramaId)),
            await db.Set<ProdutoDaEtapa>().CountAsync(p => etapas.Contains(p.EtapaProcessoId)),
            await db.Set<BancaRequerida>().CountAsync(b => fases.Contains(b.FaseCronogramaId)),
            await db.Set<BancaDaEtapa>().CountAsync(b => etapas.Contains(b.EtapaProcessoId)),
            await db.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == processo),
            await EstadoDaRetificacaoNoBanco.MensagensPendentesQueCitamAsync(fixture.Factory.Services, processo));
    }

    private sealed record Estado(int Fases, int Etapas, int Atos, int Publicacoes, int PublicacoesDaEtapa, int Bancas, int BancasDaEtapa, int Versoes, int Mensagens);
}
