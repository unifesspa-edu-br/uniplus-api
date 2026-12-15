namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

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

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComInclusaoEndpointTests(CascadingFixture fixture)
{
    private const string ChaveDaFase = "fase_incluida";
    private const string ChaveDaEtapa = "etapa_incluida";

    [Fact]
    public async Task Retificar_IncluiFaseEtapaEManifestacao_PreservaAVersaoAnterior()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_IncluiFaseEtapaEManifestacao_PreservaAVersaoAnterior));
        string tipo = await SemearTipoDeFaseAsync();
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, "ETAPA_INCLUSAO_TESTE");
        (JsonObject original, string etagAnterior) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        string hashAnterior = (await VersoesEmOrdemAsync(fixture, processo))[0].HashConfiguracao;
        JsonObject alterado = original.DeepClone().AsObject();
        AcrescentarFaseEEtapa(alterado, tipo, DateTimeOffset.UtcNow.AddDays(30), ChaveDaFase);
        alterado["manifestacaoDeInteresse"] = "UMA_VEZ";

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        etagAtual.Should().NotBe(etagAnterior);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        ConferirPartes(original["cronograma"]!["fases"]!.AsArray(), atual["cronograma"]!["fases"]!.AsArray(), ChaveDaFase);
        ConferirPartes(original["etapas"]!.AsArray(), atual["etapas"]!.AsArray(), ChaveDaEtapa);
        atual["manifestacaoDeInteresse"]!.GetValue<string>().Should().Be("UMA_VEZ");
        (JsonObject antiga, string etagDaAntiga) = await ExportarPrimeiraAsync(cliente, processo);
        JsonNode.DeepEquals(original, antiga).Should().BeTrue();
        etagDaAntiga.Should().Be(etagAnterior);
        (await VersoesEmOrdemAsync(fixture, processo))[0].HashConfiguracao.Should().Be(hashAnterior);
        await ConferirPersistenciaAsync(processo);
    }

    [Fact]
    public async Task Retificar_TipoDaFaseInexistente_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_TipoDaFaseInexistente_RecusaSemGravar));
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, "ETAPA_INCLUSAO_TESTE");
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterado = original.DeepClone().AsObject();
        int posicao = alterado["cronograma"]!["fases"]!.AsArray().Count;
        AcrescentarFaseEEtapa(alterado, "TIPO_INEXISTENTE_TESTE", DateTimeOffset.UtcNow.AddDays(30), ChaveDaFase);
        alterado["manifestacaoDeInteresse"] = "UMA_VEZ";
        Estado antes = await EstadoAsync(processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString())
            .Should().NotBeEmpty().And.OnlyContain(campo => campo!.StartsWith($"/cronograma/fases/{posicao}/", StringComparison.Ordinal));
        (await EstadoAsync(processo)).Should().Be(antes);
        (JsonObject depois, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(original, depois).Should().BeTrue();
        etagDepois.Should().Be(etag);
    }

    [Fact]
    public async Task Retificar_FaseNovaEExistenteIniciadas_RecusaInclusoesSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_FaseNovaEExistenteIniciadas_RecusaInclusoesSemGravar));
        string tipo = await SemearTipoDeFaseAsync();
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, "ETAPA_INCLUSAO_TESTE");
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterado = original.DeepClone().AsObject();
        string faseExistente = alterado["cronograma"]!["fases"]![0]!["chave"]!.GetValue<string>();
        AcrescentarFaseEEtapa(alterado, tipo, DateTimeOffset.UtcNow.AddDays(-2), faseExistente);
        MudarOFimDaPrimeiraFase(alterado, -1);
        Estado antes = await EstadoAsync(processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        string[] codigos = [.. problema.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()!)];
        codigos.Should().Contain("uniplus.selecao.retificacao.fase_nova_ja_iniciada")
            .And.Contain("uniplus.selecao.retificacao.etapa_nova_em_fase_iniciada");
        codigos.Length.Should().BeGreaterThan(2);
        (await EstadoAsync(processo)).Should().Be(antes);
        (JsonObject depois, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(original, depois).Should().BeTrue();
        etagDepois.Should().Be(etag);
    }

    private static void AcrescentarFaseEEtapa(JsonObject documento, string tipo, DateTimeOffset inicio, string faseDaEtapa)
    {
        documento["cronograma"]!["fases"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = ChaveDaFase,
            ["tipoFaseCodigo"] = tipo,
            ["unidadeResponsavelCodigo"] = "CEPS",
            ["inicio"] = NoFormatoDoDocumento(inicio),
            ["fim"] = NoFormatoDoDocumento(inicio.AddDays(5)),
        });
        JsonObject etapa = documento["etapas"]![0]!.DeepClone().AsObject();
        etapa.Remove("id");
        etapa["chave"] = ChaveDaEtapa;
        etapa["nome"] = "Avaliação adicional";
        etapa["tipoEtapaCodigo"] = "ETAPA_INCLUSAO_TESTE";
        etapa["faseChave"] = faseDaEtapa;
        documento["etapas"]!.AsArray().Add(etapa);
    }

    private static string NoFormatoDoDocumento(DateTimeOffset instante) =>
        instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);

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

    private async Task<string> SemearTipoDeFaseAsync()
    {
        const string codigo = "MATRICULA";
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await db.TiposFase.ToListAsync()).Exists(tipo => tipo.Codigo.Valor == codigo))
        {
            return codigo;
        }

        Result<TipoFase> resultado = TipoFase.Criar(codigo, "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        db.TiposFase.Add(resultado.Value!);
        await db.SaveChangesAsync();
        return codigo;
    }

    private async Task<Estado> EstadoAsync(Guid processo)
    {
        await AguardarAPublicacaoAssentadaAsync(fixture, processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return new Estado(await db.FasesCronograma.CountAsync(f => f.ProcessoSeletivoId == processo),
            await db.EtapasProcesso.CountAsync(e => e.ProcessoSeletivoId == processo),
            await db.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == processo),
            await db.AtosDoProcesso.CountAsync(a => a.ProcessoSeletivoId == processo),
            await EstadoDaRetificacaoNoBanco.MensagensPendentesQueCitamAsync(fixture.Factory.Services, processo));
    }

    private async Task ConferirPersistenciaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<FaseCronograma> fases = await db.FasesCronograma.AsNoTracking().Where(f => f.ProcessoSeletivoId == processo).OrderBy(f => f.Ordem).ToListAsync();
        List<EtapaProcesso> etapas = await db.EtapasProcesso.AsNoTracking().Where(e => e.ProcessoSeletivoId == processo).OrderBy(e => e.Ordem).ToListAsync();
        fases[^1].Chave.Valor.Should().Be(ChaveDaFase);
        fases[^1].UnidadeResponsavel!.Codigo.Should().Be("CEPS");
        etapas[^1].Chave.Valor.Should().Be(ChaveDaEtapa);
        etapas[^1].FaseCodigo.Should().Be(fases[^1].Codigo);
        ProcessoSeletivo raiz = await db.Set<ProcessoSeletivo>().AsNoTracking().SingleAsync(p => p.Id == processo);
        raiz.ManifestacaoDeInteresse.Should().NotBeNull();
    }

    private static async Task<(JsonObject Documento, string ETag)> ExportarPrimeiraAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao?versao=1", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject(), resposta.Headers.ETag!.Tag);
    }

    private sealed record Estado(int Fases, int Etapas, int Versoes, int Atos, int Mensagens);
}
