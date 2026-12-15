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
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComMotivosEAtosDaInclusaoTests(CascadingFixture fixture)
{
    private const string Fase = "fase_nova_motivos";
    private const string Etapa = "etapa_nova_motivos";
    private const string TipoEtapa = "ETAPA_INCLUSAO_TESTE";

    [Fact]
    public async Task Retificar_MotivosAtivosNaFaseENaEtapa_GravaNaNovaVersaoEPreservaAnterior()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PrepararAsync(nameof(Retificar_MotivosAtivosNaFaseENaEtapa_GravaNaNovaVersaoEPreservaAnterior));
        string codigo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        string hash = (await VersoesEmOrdemAsync(fixture, processo))[0].HashConfiguracao;
        JsonObject alterado = original.DeepClone().AsObject();
        AcrescentarPartes(alterado);
        AcrescentarMotivo(alterado, "faseChave", Fase, codigo);
        AcrescentarMotivo(alterado, "etapaChave", Etapa, codigo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirVersoesAsync(cliente, processo, original, etag, hash, codigo);
    }

    private async Task ConferirVersoesAsync(HttpClient cliente, Guid processo, JsonObject original, string etag, string hash, string codigo)
    {
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        etagAtual.Should().NotBe(etag);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        ConferirMotivosExportados(atual, codigo);
        (JsonObject antiga, string etagAntiga) = await ExportarPrimeiraAsync(cliente, processo);
        JsonNode.DeepEquals(original, antiga).Should().BeTrue();
        etagAntiga.Should().Be(etag);
        (await VersoesEmOrdemAsync(fixture, processo))[0].HashConfiguracao.Should().Be(hash);
        await ConferirMotivosPersistidosAsync(processo, codigo, atual);
    }

    private static void ConferirMotivosExportados(JsonObject atual, string codigo)
    {
        JsonArray motivos = atual["motivosDeDecisao"]!.AsArray();
        motivos.Count(m => m!["codigo"]!.GetValue<string>() == codigo).Should().Be(2);
        motivos.Should().Contain(m => m!["faseChave"] != null && m["faseChave"]!.GetValue<string>() == Fase && m["codigo"]!.GetValue<string>() == codigo);
        motivos.Should().Contain(m => m!["etapaChave"] != null && m["etapaChave"]!.GetValue<string>() == Etapa && m["codigo"]!.GetValue<string>() == codigo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_MotivoInexistenteOuDesativado_RecusaNaPosicaoSemGravar(bool desativado)
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PrepararAsync(nameof(Retificar_MotivoInexistenteOuDesativado_RecusaNaPosicaoSemGravar));
        string codigo = desativado ? await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services) : "MOTIVO_INEXISTENTE_TESTE";
        if (desativado) await MotivoDoCadastroDeTeste.DesativarAsync(fixture.Factory.Services, codigo);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterado = original.DeepClone().AsObject();
        AcrescentarPartes(alterado);
        int posicao = alterado["motivosDeDecisao"]!.AsArray().Count;
        AcrescentarMotivo(alterado, "etapaChave", Etapa, codigo);
        Estado antes = await EstadoAsync(processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        if (desativado)
        {
            await ConferirRecusaAsync(resposta, $"/motivosDeDecisao/{posicao}");
        }
        else
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
            using JsonDocument problema = JsonDocument.Parse(corpo);
            problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.motivo_de_decisao.nao_encontrado");
        }
        await ConferirSemGravacaoAsync(cliente, processo, original, etag, antes);
    }

    [Fact]
    public async Task Retificar_AtoInexistenteNaFaseNova_RecusaNaPosicaoSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PrepararAsync(nameof(Retificar_AtoInexistenteNaFaseNova_RecusaNaPosicaoSemGravar));
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterado = original.DeepClone().AsObject();
        int posicao = alterado["cronograma"]!["fases"]!.AsArray().Count;
        AcrescentarPartes(alterado);
        JsonNode fase = alterado["cronograma"]!["fases"]![posicao]!;
        fase["publicacoesPrevistas"] = new JsonArray(new JsonObject { ["atoCodigo"] = "ATO_INEXISTENTE_TESTE", ["papel"] = "DEFINITIVO" });
        Estado antes = await EstadoAsync(processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        await ConferirRecusaAsync(resposta, $"/cronograma/fases/{posicao}/publicacoesPrevistas/0");
        await ConferirSemGravacaoAsync(cliente, processo, original, etag, antes);
    }

    private async Task<(HttpClient, Guid, Guid)> PrepararAsync(string nome)
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nome);
        await SemearFaseAsync();
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, TipoEtapa);
        return (cliente, processo, documento);
    }

    private async Task SemearFaseAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await db.TiposFase.ToListAsync()).Exists(t => t.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> criado = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        criado.IsSuccess.Should().BeTrue(criado.Error?.Message);
        db.TiposFase.Add(criado.Value!);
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
            ["tiposDeDecisao"] = new JsonArray("ANALISE_DOCUMENTAL"),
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
        etapa["tiposDeDecisao"] = new JsonArray("ANALISE_DOCUMENTAL");
        documento["etapas"]!.AsArray().Add(etapa);
    }

    private static string Formatar(DateTimeOffset instante) => instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

    private static void AcrescentarMotivo(JsonObject documento, string campo, string chave, string codigo) =>
        documento["motivosDeDecisao"]!.AsArray().Add(new JsonObject
        {
            [campo] = chave,
            ["tipoDeDecisaoCodigo"] = "ANALISE_DOCUMENTAL",
            ["codigo"] = codigo,
            ["justificativaDaInclusao"] = "Necessário para a nova configuração",
        });

    private async Task ConferirMotivosPersistidosAsync(Guid processo, string codigo, JsonObject atual)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<MotivoDeDecisaoDoProcesso> motivos = await db.Set<MotivoDeDecisaoDoProcesso>().AsNoTracking().Where(m => m.ProcessoSeletivoId == processo).ToListAsync();
        MotivoDeDecisaoDoProcesso[] novos = [.. motivos.Where(m => m.Codigo.Valor == codigo)];
        novos.Should().HaveCount(2).And.OnlyContain(m => m.Vigencia.VersaoDoEditalDeEntrada == 2);
        Guid faseId = atual["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == Fase)!["id"]!.GetValue<Guid>();
        Guid etapaId = atual["etapas"]!.AsArray().Single(e => e!["chave"]!.GetValue<string>() == Etapa)!["id"]!.GetValue<Guid>();
        FaseCronograma fase = await db.FasesCronograma.AsNoTracking().SingleAsync(f => f.Id == faseId);
        fase.Chave.Valor.Should().Be(Fase);
        novos.Should().Contain(m => m.Lugar.TipoFaseOrigemId == fase.TipoFaseOrigemId);
        novos.Should().Contain(m => m.Lugar.EtapaProcessoId == etapaId);
        (await db.EtapasProcesso.AsNoTracking().SingleAsync(e => e.Id == etapaId)).Chave.Valor.Should().Be(Etapa);
    }

    private async Task<Estado> EstadoAsync(Guid processo)
    {
        await AguardarAPublicacaoAssentadaAsync(fixture, processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid[] fases = await db.FasesCronograma.Where(f => f.ProcessoSeletivoId == processo).Select(f => f.Id).ToArrayAsync();
        Guid[] etapas = await db.EtapasProcesso.Where(e => e.ProcessoSeletivoId == processo).Select(e => e.Id).ToArrayAsync();
        return new(fases.Length, etapas.Length, await db.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == processo),
            await db.AtosDoProcesso.CountAsync(a => a.ProcessoSeletivoId == processo),
            await db.Set<ProdutoDaFase>().CountAsync(p => fases.Contains(p.FaseCronogramaId)),
            await db.Set<ProdutoDaEtapa>().CountAsync(p => etapas.Contains(p.EtapaProcessoId)),
            await db.Set<BancaRequerida>().CountAsync(b => fases.Contains(b.FaseCronogramaId)),
            await db.Set<BancaDaEtapa>().CountAsync(b => etapas.Contains(b.EtapaProcessoId)),
            await db.Set<MotivoDeDecisaoDoProcesso>().CountAsync(m => m.ProcessoSeletivoId == processo),
            await EstadoDaRetificacaoNoBanco.MensagensPendentesQueCitamAsync(fixture.Factory.Services, processo));
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string ponteiro)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        string[] campos = [.. problema.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()!)];
        campos.Should().Contain(c => c == ponteiro || c.StartsWith(ponteiro + "/", StringComparison.Ordinal));
    }

    private async Task ConferirSemGravacaoAsync(HttpClient cliente, Guid processo, JsonObject original, string etag, Estado antes)
    {
        (await EstadoAsync(processo)).Should().Be(antes);
        (JsonObject depois, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(original, depois).Should().BeTrue();
        etagDepois.Should().Be(etag);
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

    private sealed record Estado(int Fases, int Etapas, int Versoes, int Atos, int Produtos, int ProdutosDaEtapa, int BancasDaFase, int BancasDaEtapa, int Motivos, int Mensagens);
}
