namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDaPreAnaliseSemeadaTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_pre_analise_semeada";
    private const string PreAnalise = "BANCA_PRE_ANALISE_DOCUMENTAL";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task Publicar_PreAnaliseComTipoSemeado_CongelaVinculosERecusaOutroPapel()
    {
        (Guid tipoId, string tipoEtapa) = await PrepararCatalogoAsync();
        RascunhoPronto valido = await CriarAsync(tipoEtapa, PreAnalise);
        using HttpResponseMessage publicada = await _cenario.PublicarAsync(Conta, valido);
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        ConferirEnvelope(await LerEnvelopeAsync(valido.Id), tipoId, valido.Documento);
        RascunhoPronto invalido = await CriarAsync(tipoEtapa, "BANCA_ANALISE_DOCUMENTAL");
        using HttpResponseMessage recusada = await _cenario.PublicarAsync(Conta, invalido);
        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await recusada.Content.ReadAsStringAsync());
        string corpo = await recusada.Content.ReadAsStringAsync();
        corpo.Should().Contain("uniplus.selecao.banca.papel_incompativel_com_etapa_de_conferencia");
    }

    private async Task<(Guid TipoId, string TipoEtapa)> PrepararCatalogoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string sql = "SELECT codigo || '|' || papel || '|' || exige_duas_ou_mais_bancas::text || '|' || encerra_recurso_na_primeira_instancia::text || '|' || array_to_string(tipos_de_decisao_julgados, ',') AS \"Value\" FROM configuracao.tipos_de_banca WHERE codigo = 'BANCA_PRE_ANALISE_DOCUMENTAL' AND NOT is_deleted";
        (await banco.Database.SqlQueryRaw<string>(sql).SingleAsync()).Should().Be("BANCA_PRE_ANALISE_DOCUMENTAL|CONFERE_E_PEDE_REENVIO|false|false|");
        Guid id = await banco.TiposBanca.Where(b => b.Codigo == Unifesspa.UniPlus.Regras.Enums.TipoDeBanca.PreAnaliseDocumental).Select(b => b.Id).SingleAsync();
        string codigo = $"CONFERENCIA_{Guid.NewGuid():N}".ToUpperInvariant();
        TipoEtapa etapa = TipoEtapa.Criar(codigo, "Conferência", null, false, false, false, admiteConferencia: true).Value!;
        banco.TiposEtapa.Add(etapa);
        await banco.SaveChangesAsync();
        return (id, codigo);
    }

    private Task<RascunhoPronto> CriarAsync(string tipoEtapa, string banca) =>
        _cenario.CriarRascunhoCompletoAsync(Conta, documento => Preparar(documento, tipoEtapa, banca));

    private static void Preparar(JsonObject documento, string tipoEtapa, string banca)
    {
        JsonArray fases = documento["cronograma"]!["fases"]!.AsArray();
        JsonObject formulario = documento["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!.AsObject();
        string produtora = formulario["faseChave"]!.GetValue<string>();
        string faseDaAnalise = documento["etapas"]![0]!["faseChave"]!.GetValue<string>();
        fases.Single(f => f!["chave"]!.GetValue<string>() == produtora).Should().NotBeNull();
        documento["etapas"]!.AsArray().Add(EtapaDeConferencia(tipoEtapa, banca, faseDaAnalise, produtora));
        documento["etapas"]!.AsArray().Add(EtapaDeAnalise(faseDaAnalise));
    }

    private static JsonObject EtapaDeConferencia(string tipo, string banca, string fase, string produtora) => new()
    {
        ["chave"] = "conferir",
        ["nome"] = "Conferência documental",
        ["tipoEtapaCodigo"] = tipo,
        ["carater"] = "CONFERENCIA",
        ["faseChave"] = fase,
        ["faseProdutoraChave"] = produtora,
        ["condicaoDoPublico"] = JsonNode.Parse("""[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]]"""),
        ["bancas"] = new JsonArray(BancaDeConferencia(banca)),
    };

    private static JsonObject BancaDeConferencia(string banca) => new()
    {
        ["chave"] = "banca_conferencia",
        ["tipoBancaCodigo"] = banca,
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = new JsonObject { ["modo"] = "ATO_INDIVIDUAL", ["integrantes"] = 1, ["suplentes"] = 0 },
    };

    private static JsonObject EtapaDeAnalise(string fase) => new()
    {
        ["chave"] = "analise_documental",
        ["nome"] = "Análise documental",
        ["tipoEtapaCodigo"] = "ANALISE_DOCUMENTAL",
        ["carater"] = "ELIMINATORIA",
        ["faseChave"] = fase,
        ["etapaDePreAnaliseChave"] = "conferir",
        ["condicaoDoPublico"] = JsonNode.Parse("""[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]]"""),
    };

    private async Task<JsonObject> LerEnvelopeAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string json = await banco.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processo && v.NumeroVersao == 1)
            .Select(v => v.ConfiguracaoCongelada).SingleAsync();
        return JsonNode.Parse(json)!.AsObject();
    }

    private static void ConferirEnvelope(JsonObject envelope, Guid tipoId, JsonObject documento)
    {
        JsonArray etapas = envelope["etapas"]!.AsArray();
        JsonNode analise = etapas.Single(e => e!["chave"]!.GetValue<string>() == "analise_documental")!;
        JsonNode conferencia = etapas.Single(e => e!["chave"]!.GetValue<string>() == "conferir")!;
        JsonNode banca = conferencia["bancas"]!.AsArray().Should().ContainSingle().Subject!;
        analise["etapaDePreAnaliseChave"]!.GetValue<string>().Should().Be("conferir");
        conferencia["faseProdutoraChave"]!.GetValue<string>().Should().Be(documento["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!["faseChave"]!.GetValue<string>());
        ConferirBanca(banca, tipoId);
        ConferirFormulario(envelope, conferencia);
    }

    private static void ConferirFormulario(JsonObject envelope, JsonNode conferencia)
    {
        JsonNode fase = envelope["cronogramaFases"]!["fases"]!.AsArray().Single(f =>
            f!["chave"]!.GetValue<string>() == conferencia["faseProdutoraChave"]!.GetValue<string>())!;
        JsonNode formulario = envelope["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!;
        formulario["faseId"]!.GetValue<Guid>().Should().Be(fase["id"]!.GetValue<Guid>());
        formulario["paginas"]!.AsArray().Should().NotBeEmpty();
    }

    private static void ConferirBanca(JsonNode banca, Guid tipoId)
    {
        banca["tipoBancaOrigemId"]!.GetValue<Guid>().Should().Be(tipoId);
        banca["codigo"]!.GetValue<string>().Should().Be(PreAnalise);
        banca["papel"]!.GetValue<string>().Should().Be("CONFERE_E_PEDE_REENVIO");
        banca["exigeDuasOuMaisBancas"]!.GetValue<bool>().Should().BeFalse();
        banca["encerraRecursoNaPrimeiraInstancia"]!.GetValue<bool>().Should().BeFalse();
        banca["tiposDeDecisaoJulgados"]!.AsArray().Should().BeEmpty();
        banca["regraDeDeliberacao"]!["modo"]!.GetValue<string>().Should().Be("ATO_INDIVIDUAL");
        banca["regraDeDeliberacao"]!["desempate"].Should().BeNull();
        banca["regraDeDeliberacao"]!["encerramento"].Should().BeNull();
    }
}
