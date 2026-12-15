namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class PrazoDeEnvioDoFormularioNaPublicacaoEndpointTests(CascadingFixture fixture)
{
    private const string Banca = "BANCA";
    private const string Herdado = "HERDADO";
    private static readonly DateTimeOffset Inicio = Data(1);
    private static readonly DateTimeOffset Fim = Data(20);

    [Fact]
    public async Task Publicar_DoisFormularios_ConsultaEEnvelopeGuardamOsPrazos()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid processo, Guid documento) = await SemearAsync(new JanelaDeTempo(Inicio, Data(10)));
        await PublicarAsync(client, processo, documento);

        await ConferirConsultaAsync(client, processo, Banca, Inicio, Data(10));
        await ConferirConsultaAsync(client, processo, Herdado, Inicio, Fim);
        JsonArray formularios = await FormulariosDaVersaoAsync(processo);
        ConferirEnvelope(formularios, Banca, Inicio, Data(10), Inicio, Data(10));
        ConferirEnvelope(formularios, Herdado, null, null, Inicio, Fim);
    }

    [Fact]
    public async Task Publicar_SomenteFimDeclarado_HerdaInicioDaFase()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid processo, Guid documento) = await SemearAsync(new JanelaDeTempo(null, Data(15)));
        await PublicarAsync(client, processo, documento);

        await ConferirConsultaAsync(client, processo, Banca, Inicio, Data(15));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Publicar_PrazoInvalido_RetornaCausasEmOrdemComPonteirosExatos(int cenario)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid processo, Guid documento) = await SemearAsync(PrazoInvalido(cenario));
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processo, documento);
        await ConferirErrosAsync(resposta, cenario, 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Retificar_PrazoInvalido_RetornaCausasEmOrdemComPonteirosExatos(int cenario)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid processo, Guid documento) = await SemearAsync(PrazoPublicado(cenario));
        await PublicarAsync(client, processo, documento);
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processo);
        AlterarFase(configuracao, cenario);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo));
        corpo["configuracao"] = configuracao;
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processo, corpo, etag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        await ConferirErrosAsync(resposta, cenario, 0);
    }

    private static JanelaDeTempo PrazoPublicado(int cenario) => cenario switch
    {
        0 => new(Inicio, Data(10)),
        1 => new(null, Data(10)),
        _ => new(Data(10), null),
    };

    private static void AlterarFase(JsonObject configuracao, int cenario)
    {
        configuracao["formularios"]![0]!["codigo"]!.GetValue<string>().Should().Be(Banca);
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == "fase_banca")!;
        (DateTimeOffset inicio, DateTimeOffset fim) = cenario switch
        {
            0 => (Data(2), Data(9)),
            1 => (Data(11), Fim),
            _ => (Inicio, Data(9)),
        };
        fase["inicio"] = inicio.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        fase["fim"] = fim.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static JanelaDeTempo PrazoInvalido(int cenario) => cenario switch
    {
        0 => new(Inicio.AddDays(-1), Fim.AddDays(1)),
        1 => new(null, Inicio.AddDays(-1)),
        2 => new(Fim.AddDays(1), null),
        _ => throw new ArgumentOutOfRangeException(nameof(cenario)),
    };

    private static async Task ConferirErrosAsync(HttpResponseMessage resposta, int cenario, int indice)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        JsonElement[] erros = [.. problema.RootElement.GetProperty("errors").EnumerateArray()];
        erros.Select(e => e.GetProperty("code").GetString()).Should().Equal(CodigosEsperados(cenario));
        erros.Select(e => e.GetProperty("field").GetString()).Should().Equal(CamposEsperados(cenario, indice));
    }

    private static string[] CodigosEsperados(int cenario)
    {
        const string Prefixo = "uniplus.selecao.formulario_processo.prazo_de_envio_";
        return cenario == 0
            ? [Prefixo + "comeca_antes_da_fase", Prefixo + "termina_depois_da_fase"]
            : [Prefixo + "comeca_depois_do_fim"];
    }

    private static string[] CamposEsperados(int cenario, int indice) => cenario switch
    {
        0 => [$"/formularios/{indice}/inicioDoEnvio", $"/formularios/{indice}/fimDoEnvio"],
        1 => [$"/formularios/{indice}/fimDoEnvio"],
        _ => [$"/formularios/{indice}/inicioDoEnvio"],
    };

    [Fact]
    public async Task Retificar_FimDaFaseAlterado_FormularioHerdaNovoFim()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid processo, Guid documento) = await SemearAsync(new JanelaDeTempo(Inicio, Data(10)));
        await PublicarAsync(client, processo, documento);
        await RetificarFimAsync(client, processo);
        await ConferirConsultaAsync(client, processo, Herdado, Inicio, Data(25));
    }

    private async Task RetificarFimAsync(HttpClient client, Guid processo)
    {
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processo);
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == "fase_banca")!;
        fase["fim"] = Data(25).ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo));
        corpo["configuracao"] = configuracao;
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processo, corpo, etag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<(Guid Processo, Guid Documento)> SemearAsync(JanelaDeTempo prazo)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        FaseCronograma fase = CriarFase();
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Prazos {Guid.CreateVersion7()}",
            FasesAdicionais = [fase],
            Complementar = processo => DefinirFormularios(processo, fase.Id, prazo),
        };
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes);
        return (processo.Id, documento.Id);
    }

    private static FaseCronograma CriarFase() => FaseCronograma.Criar(ChaveLocal.Criar("fase_banca").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "CHAMADA", OrigemDataFase.NaExecucao, false, false, false, false),
        new DecisoesDeCronogramaDaFase(2, Inicio, Fim, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), []).Value!;

    private static void DefinirFormularios(ProcessoSeletivo processo, Guid faseId, JanelaDeTempo prazo)
    {
        processo.DefinirFormularioSemConjuntoBasico(Banca, faseId, false);
        processo.DefinirFormularioSemConjuntoBasico(Herdado, faseId, false);
        processo.FormularioDoCodigo(Banca)!.DeclararPrazoDeEnvio(prazo);
    }

    private static async Task PublicarAsync(HttpClient client, Guid processo, Guid documento)
    {
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processo, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirConsultaAsync(HttpClient client, Guid processo, string codigo, DateTimeOffset inicio, DateTimeOffset fim)
    {
        using HttpResponseMessage resposta = await client.GetAsync($"/api/selecao/processos-seletivos/{processo}/formularios/{codigo}");
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement prazo = json.RootElement.GetProperty("prazoDeEnvio");
        prazo.GetProperty("inicio").GetDateTimeOffset().Should().Be(inicio);
        prazo.GetProperty("fim").GetDateTimeOffset().Should().Be(fim);
    }

    private async Task<JsonArray> FormulariosDaVersaoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string bytes = await db.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processo)
            .Select(v => v.ConfiguracaoCongelada).SingleAsync();
        return JsonNode.Parse(bytes)!["formularios"]!.AsArray();
    }

    private static void ConferirEnvelope(JsonArray formularios, string codigo, DateTimeOffset? declaradoInicio, DateTimeOffset? declaradoFim, DateTimeOffset inicio, DateTimeOffset fim)
    {
        JsonNode formulario = formularios.Single(f => f!["codigo"]!.GetValue<string>() == codigo)!;
        Instante(formulario["inicioDoEnvio"]).Should().Be(declaradoInicio);
        Instante(formulario["fimDoEnvio"]).Should().Be(declaradoFim);
        formulario["prazoDeEnvio"]!["inicio"]!.GetValue<DateTimeOffset>().Should().Be(inicio);
        formulario["prazoDeEnvio"]!["fim"]!.GetValue<DateTimeOffset>().Should().Be(fim);
    }

    private static DateTimeOffset? Instante(JsonNode? valor) => valor?.GetValue<DateTimeOffset>();

    private static DateTimeOffset Data(int dia) => new(2027, 3, dia, 0, 0, 0, TimeSpan.Zero);
}
